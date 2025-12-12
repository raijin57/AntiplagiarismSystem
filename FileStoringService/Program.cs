using FileStoringService;
using FileStoringService.Services;
using FileStoringService.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

var isDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
var defaultHost = isDocker ? "postgres" : "localhost";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString =
        $"Host={defaultHost};Port=5432;Database=filedb;Username=postgres;Password=mysecretpassword;";
}
else if (!isDocker && connectionString.Contains("Host=postgres", StringComparison.OrdinalIgnoreCase))
{
    connectionString = connectionString.Replace("Host=postgres", $"Host={defaultHost}", StringComparison.OrdinalIgnoreCase);
}

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    const int maxAttempts = 10;
    const int delaySeconds = 2;
    var attempt = 0;
    while (true)
    {
        try
        {
            dbContext.Database.EnsureCreated();
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts - 1)
        {
            attempt++;
            logger.LogWarning(ex, "Database not ready, retrying in {Delay}s (attempt {Attempt}/{Max})", delaySeconds, attempt, maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
        }
    }
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseRouting();
app.UseAuthorization();
app.MapControllers();

var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
app.Urls.Add($"http://0.0.0.0:{port}");

app.Run();
