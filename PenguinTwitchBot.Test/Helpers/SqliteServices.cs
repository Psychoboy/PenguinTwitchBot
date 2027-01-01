using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Core.Database;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Test.Helpers
{
    /// <summary>A scope factory over a real SQLite schema, for services that query through <see cref="IUnitOfWork"/>.</summary>
    internal sealed class SqliteServices : IDisposable
    {
        private readonly SqliteConnection _connection = SqliteTestDatabase.CreateConnection();
        private readonly ServiceProvider _provider;

        public SqliteServices()
        {
            _provider = new ServiceCollection()
                .AddLogging()
                .AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection))
                .AddScoped<IUnitOfWork, UnitOfWork>()
                .BuildServiceProvider();
        }

        public IServiceScopeFactory Scopes => _provider.GetRequiredService<IServiceScopeFactory>();

        public async Task AddAsync(params object[] rows)
        {
            await using var scope = Scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AddRange(rows);
            await context.SaveChangesAsync();
        }

        public async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
        {
            await using var scope = Scopes.CreateAsyncScope();
            return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        }

        public void Dispose()
        {
            _provider.Dispose();
            _connection.Dispose();
        }
    }
}
