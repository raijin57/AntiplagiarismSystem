using FileStoringService.Models;
using Microsoft.EntityFrameworkCore;

namespace FileStoringService
{
    public class ApplicationDbContext : DbContext
    {
        public DbSet<FileEntity> Files { get; set; }

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }
    }
}