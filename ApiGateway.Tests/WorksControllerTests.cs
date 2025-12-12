using ApiGateway.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http.Json;

namespace ApiGateway.Tests;

public class WorksControllerTests
{
    private class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public StubHttpClientFactory(HttpClient client) => _client = client;
        public HttpClient CreateClient(string name = "") => _client;
    }

    private class FuncHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public FuncHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }

    private static WorksController CreateController(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new FuncHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStoringService:BaseUrl"] = "http://filestoringservice:8080",
                ["FileAnalysisService:BaseUrl"] = "http://fileanalysisservice:8080"
            })
            .Build();

        return new WorksController(new StubHttpClientFactory(httpClient), config, NullLogger<WorksController>.Instance);
    }

    [Fact]
    public async Task UploadWork_ReturnsOk()
    {
        // Arrange
        var fileBytes = new byte[] { 1, 2, 3 };
        var controller = CreateController(req =>
        {
            if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath.Contains("/api/file/upload"))
                return JsonResponse(new UploadResponse { WorkId = 10 });
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath.Contains("/api/file/10/download"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(fileBytes) };
            if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath.Contains("/api/analysis/analyze"))
                return new HttpResponseMessage(HttpStatusCode.OK);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var formFile = new FormFile(new MemoryStream(fileBytes), 0, fileBytes.Length, "file", "file.txt");
        var request = new UploadWorkRequest
        {
            File = formFile,
            StudentName = "John",
            AssignmentId = "A1"
        };

        // Act
        var result = await controller.UploadWork(request) as OkObjectResult;

        // Assert
        Assert.NotNull(result);
        dynamic payload = result!.Value!;
        Assert.Equal(10, (int)payload.WorkId);
        Assert.Equal("John", (string)payload.StudentName);
        Assert.Equal("A1", (string)payload.AssignmentId);
    }

    [Fact]
    public async Task GetWork_ReturnsNotFound_WhenFileServiceReturns404()
    {
        // Arrange
        var controller = CreateController(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath.Contains("/api/file/5"))
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        // Act
        var result = await controller.GetWork(5);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    private static HttpResponseMessage JsonResponse<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
}
