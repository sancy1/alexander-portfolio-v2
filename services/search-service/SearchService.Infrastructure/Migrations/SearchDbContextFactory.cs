using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Npgsql;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Migrations;

public sealed class SearchDbContextFactory : IDesignTimeDbContextFactory<SearchDbContext>
{
    private static readonly string[] EnvNames =
        { "DATABASE_URL", "ConnectionStrings__DefaultConnection", "ConnectionStrings__SearchDb", "SEARCH_DB_CONNECTION" };

    public SearchDbContext CreateDbContext(string[] args)
    {
        // Load .env file if it exists
        LoadEnvFile();

        var (raw, source) = Find(args);
        Console.Error.WriteLine($"[SearchDbContextFactory] connection source: {source}");

        var options = new DbContextOptionsBuilder<SearchDbContext>()
            .UseNpgsql(ToNpgsql(raw),
                o => o.MigrationsAssembly(typeof(SearchDbContext).Assembly.GetName().Name))
            .Options;
        return new SearchDbContext(options);
    }

    private static void LoadEnvFile()
    {
        var envCandidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), ".env"),
            Path.Combine(AppContext.BaseDirectory, ".env"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".env")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".env")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env"))
        };

        foreach (var path in envCandidates)
        {
            if (File.Exists(path))
            {
                Env.Load(path);
                Console.Error.WriteLine($"[SearchDbContextFactory] Loaded .env from: {path}");
                break;
            }
        }
    }

    private static (string Value, string Source) Find(string[] args)
    {
        // 1. Explicit: dotnet ef database update -- "<connection string or URL>"
        var arg = args.FirstOrDefault(a => a.Contains('=') || a.Contains("://"));
        if (arg is not null) return (arg, "command-line argument");

        // 2. Environment variables
        foreach (var name in EnvNames)
        {
            var v = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(v)) return (v, "environment variable " + name);
        }

        // 3. appsettings files, searching the current directory, the build output and their parents
        foreach (var dir in CandidateDirs())
        {
            var cfg = new ConfigurationBuilder().SetBasePath(dir)
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .Build();
            var v = cfg.GetConnectionString("DefaultConnection") ?? cfg.GetConnectionString("SearchDb");
            if (!string.IsNullOrWhiteSpace(v)) return (v, "appsettings in " + dir);
        }

        // 4. Nothing found: fine for 'migrations add' and 'script', which need no live database.
        Console.Error.WriteLine("[SearchDbContextFactory] WARNING: no connection string found; using a placeholder.");
        return ("Host=localhost;Database=design_time;Username=x;Password=x", "placeholder");
    }

    private static IEnumerable<string> CandidateDirs()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            {
                if (seen.Add(d.FullName)) yield return d.FullName;
                var api = Path.Combine(d.FullName, "SearchService.API");
                if (Directory.Exists(api) && seen.Add(api)) yield return api;
            }
    }

    // Neon gives postgresql://user:pass@host/db?sslmode=require; Npgsql needs key=value.
    private static string ToNpgsql(string raw)
    {
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return raw;

        var uri = new Uri(raw);
        var user = uri.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(user[0]),
            Password = user.Length > 1 ? Uri.UnescapeDataString(user[1]) : null,
            SslMode = SslMode.Require
        }.ConnectionString;
    }
}
