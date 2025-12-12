using FileAnalysisService.Data;
using FileAnalysisService.Models;
using FileAnalysisService.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http.Json;

namespace FileAnalysisService.Tests;

public class FileAnalysisServiceTests
{
    private static AnalysisDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<AnalysisDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AnalysisDbContext(options);
    }

    private class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public StubHttpClientFactory(HttpClient client) => _client = client;
        public HttpClient CreateClient(string name = "") => _client;
    }

    private static FileAnalysisService CreateService(
        string dbName,
        Func<HttpRequestMessage, HttpResponseMessage> responder,
        IConfiguration? configuration = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AnalysisDbContext>(o => o.UseInMemoryDatabase(dbName));
        var provider = services.BuildServiceProvider();

        var handler = new FuncHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var config = configuration ?? new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStoringService:BaseUrl"] = "http://filestoringservice:8080"
            })
            .Build();

        return new FileAnalysisService(
            provider.GetRequiredService<AnalysisDbContext>(),
            new StubHttpClientFactory(httpClient),
            config,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<FileAnalysisService>.Instance);
    }

    [Fact]
    public async Task AnalyzeFileAsync_CompletesReport_NoPlagiarism()
    {
        // Arrange
        var fileData = System.Text.Encoding.UTF8.GetBytes("unique text");
        var workInfo = new WorkInfo { WorkId = 1, FileName = "f", StudentName = "s", AssignmentId = "A", SubmittedAt = DateTime.UtcNow };

        var handler = new Func<HttpRequestMessage, HttpResponseMessage>(req =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("/api/file/1") && req.Method == HttpMethod.Get)
                return JsonResponse(workInfo);
            if (req.RequestUri!.AbsolutePath.Contains("/api/file/assignment/A"))
                return JsonResponse(new List<WorkInfo> { workInfo });
            if (req.RequestUri!.Host.Contains("quickchart.io"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 5, 6 }) };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(fileData) };
        });

        var service = CreateService(nameof(AnalyzeFileAsync_CompletesReport_NoPlagiarism), handler);

        // Act
        var result = await service.AnalyzeFileAsync(fileData, 1, "A");

        // Assert
        Assert.Equal("Pending", result.Status);
        await WaitForStatus(service, 1, "Completed");
        using var context = CreateContext(nameof(AnalyzeFileAsync_CompletesReport_NoPlagiarism));
        var report = context.Reports.First();
        Assert.False(report.IsPlagiarismDetected);
        Assert.NotNull(report.WordCloudImage);
        Assert.NotEmpty(report.WordCloudImage!);
    }

    [Fact]
    public async Task AnalyzeFileAsync_DetectsPlagiarism_WhenEarlierMatchExists()
    {
        // Arrange
        var fileData = System.Text.Encoding.UTF8.GetBytes("same text");
        var earlier = new WorkInfo { WorkId = 2, FileName = "f2", StudentName = "s2", AssignmentId = "A", SubmittedAt = DateTime.UtcNow.AddMinutes(-10) };
        var current = new WorkInfo { WorkId = 1, FileName = "f1", StudentName = "s1", AssignmentId = "A", SubmittedAt = DateTime.UtcNow };

        var handler = new Func<HttpRequestMessage, HttpResponseMessage>(req =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("/api/file/1") && req.Method == HttpMethod.Get)
                return JsonResponse(current);
            if (req.RequestUri!.AbsolutePath.Contains("/api/file/assignment/A"))
                return JsonResponse(new List<WorkInfo> { current, earlier });
            if (req.RequestUri!.AbsolutePath.Contains("/api/file/2/download"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(fileData) };
            if (req.RequestUri!.Host.Contains("quickchart.io"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1 }) };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(fileData) };
        });

        var service = CreateService(nameof(AnalyzeFileAsync_DetectsPlagiarism_WhenEarlierMatchExists), handler);

        // Act
        await service.AnalyzeFileAsync(fileData, 1, "A");
        await WaitForStatus(service, 1, "Completed");
        using var context = CreateContext(nameof(AnalyzeFileAsync_DetectsPlagiarism_WhenEarlierMatchExists));
        var report = context.Reports.First();
        // Assert
        Assert.True(report.IsPlagiarismDetected);
        Assert.Single(report.MatchedFiles);
    }

    private static HttpResponseMessage JsonResponse<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private static async Task WaitForStatus(FileAnalysisService service, int workId, string status, int timeoutMs = 2000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            var report = await service.GetReportAsync(workId);
            if (report != null && report.Status == status)
                return;
            await Task.Delay(50);
        }
        throw new TimeoutException("Report status did not update in time");
    }

    private class FuncHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public FuncHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
