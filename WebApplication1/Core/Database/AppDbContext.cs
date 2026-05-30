using Microsoft.EntityFrameworkCore;

namespace WolverineSqliteApp.Core.Database
{
    public class AppDbContext: DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options){ }
        public DbSet<SearchRequest> SearchRequests => Set<SearchRequest>();
    }
}
