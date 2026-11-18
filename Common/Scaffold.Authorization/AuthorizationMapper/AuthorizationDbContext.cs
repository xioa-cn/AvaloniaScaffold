using Microsoft.EntityFrameworkCore;
using Scaffold.Common.Utils.LoggerUtils;
using Scaffold.Common.Utils.Repository;
using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Authorization.AuthorizationMapper;

[DbSetMapper(typeof(AuthorizationMapperBase), Entity = DbEntityEnum.EntityBuilder)]
public partial class AuthorizationDbContext : AppDbContext {
    public string ConnectString { get; set; }

    public AuthorizationDbContext(DbContextOptions options) : base(options) {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) {
        optionsBuilder.UseSqlite(ConnectString);
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.UseLoggerFactory(DiILoggerFactory.LoggerFactory);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        this.EntityBuilder(modelBuilder);
    }
}