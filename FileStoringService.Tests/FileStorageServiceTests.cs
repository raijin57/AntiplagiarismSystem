using FileStoringService.Models;
using FileStoringService.Services;
using Microsoft.EntityFrameworkCore;

namespace FileStoringService.Tests;

public class FileStorageServiceTests
{
    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task StoreFileAsync_SavesEntityAndReturnsId()
    {
        using var context = CreateContext(nameof(StoreFileAsync_SavesEntityAndReturnsId));
        var service = new FileStorageService(context);

        // Arrange
        var fileData = new byte[] { 1, 2 };

        // Act
        var id = await service.StoreFileAsync(fileData, "file.txt", "John", "A1");

        // Assert
        var entity = await context.Files.FindAsync(id);
        Assert.NotNull(entity);
        Assert.Equal("file.txt", entity!.FileName);
        Assert.Equal("John", entity.StudentName);
        Assert.Equal("A1", entity.AssignmentId);
        Assert.Equal(fileData, entity.FileData);
    }

    [Fact]
    public async Task GetFilesByAssignmentAsync_ReturnsOrderedBySubmittedAt()
    {
        using var context = CreateContext(nameof(GetFilesByAssignmentAsync_ReturnsOrderedBySubmittedAt));
        context.Files.AddRange(
            new FileEntity { FileName = "a", AssignmentId = "A1", StudentName = "s1", SubmittedAt = new DateTime(2024, 1, 2), FileData = new byte[] { 1 } },
            new FileEntity { FileName = "b", AssignmentId = "A1", StudentName = "s2", SubmittedAt = new DateTime(2024, 1, 1), FileData = new byte[] { 2 } },
            new FileEntity { FileName = "c", AssignmentId = "A2", StudentName = "s3", SubmittedAt = new DateTime(2024, 1, 3), FileData = new byte[] { 3 } }
        );
        await context.SaveChangesAsync();
        var service = new FileStorageService(context);

        // Act
        var result = await service.GetFilesByAssignmentAsync("A1");

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("b", result[0].FileName);
        Assert.Equal("a", result[1].FileName);
    }
}
