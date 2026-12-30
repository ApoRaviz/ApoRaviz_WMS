using Npgsql;

namespace Wms.Api.Infrastructure;

internal static class FoundationDatabase
{
    // Fixed test target. The API never runs migrations or falls back to a legacy schema.
    public static void AddFoundationDatabase(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var password = configuration["FOUNDATION_DB_PASSWORD"];
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Set FOUNDATION_DB_PASSWORD for the isolated database.");

            var inCompose = configuration.GetValue<bool>("Foundation:Compose");
            var schema = configuration["Foundation:AuthSchema"] ?? "auth_preview";
            if (schema != "auth_preview" && !System.Text.RegularExpressions.Regex.IsMatch(schema, @"\Aauth_test_[a-f0-9]{32}\z"))
                throw new InvalidOperationException("Invalid isolated authentication schema.");
            var settings = new NpgsqlConnectionStringBuilder
            {
                Host = inCompose ? "foundation-db" : "127.0.0.1",
                Port = inCompose ? 5432 : 55433,
                Database = "apo_foundation_test",
                SearchPath = schema,
                Username = "foundation",
                Password = password,
                ApplicationName = "ApoRaviz.Wms.Foundation",
                Timeout = 3,
                CommandTimeout = 2,
                MaxPoolSize = 10,
                IncludeErrorDetail = false,
                PersistSecurityInfo = false
            };
            return NpgsqlDataSource.Create(settings.ConnectionString);
        });
    }
}
