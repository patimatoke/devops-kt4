using System.Text.Encodings.Web;
using System.Text.Unicode;
using Npgsql;

if (args is ["--healthcheck"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        return 1;
    }
    catch (OperationCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
});

var connectionString = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? throw new InvalidOperationException("Set CONNECTION_STRING before starting the API.");

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));

var app = builder.Build();

var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
await using (var connection = await dataSource.OpenConnectionAsync())
{
    await using var transaction = await connection.BeginTransactionAsync();
    // Serialize schema initialization when the API starts with multiple replicas.
    await using var schemaLock = new NpgsqlCommand(
        "SELECT pg_advisory_xact_lock(83005808)", connection, transaction);
    await schemaLock.ExecuteNonQueryAsync();
    await using var create = new NpgsqlCommand(
        "CREATE TABLE IF NOT EXISTS products (id SERIAL PRIMARY KEY, name TEXT NOT NULL, in_stock BOOLEAN NOT NULL DEFAULT FALSE)",
        connection, transaction);
    await create.ExecuteNonQueryAsync();
    await transaction.CommitAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/products", async (NpgsqlDataSource db) =>
{
    var list = new List<ProductItem>();
    await using var cmd = db.CreateCommand("SELECT id, name, in_stock FROM products ORDER BY id");
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        list.Add(new ProductItem(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2)));
    }
    return Results.Ok(list);
});

app.MapGet("/products/{id:int}", async (int id, NpgsqlDataSource db) =>
{
    await using var cmd = db.CreateCommand("SELECT id, name, in_stock FROM products WHERE id = $1");
    cmd.Parameters.AddWithValue(id);
    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return Results.NotFound();
    }
    return Results.Ok(new ProductItem(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2)));
});

app.MapPost("/products", async (ProductInput input, NpgsqlDataSource db) =>
{
    await using var cmd = db.CreateCommand(
        "INSERT INTO products (name, in_stock) VALUES ($1, $2) RETURNING id");
    cmd.Parameters.AddWithValue(input.Name);
    cmd.Parameters.AddWithValue(input.InStock);
    var id = (int)(await cmd.ExecuteScalarAsync())!;
    return Results.Created($"/products/{id}", new ProductItem(id, input.Name, input.InStock));
});

app.MapPut("/products/{id:int}", async (int id, ProductInput input, NpgsqlDataSource db) =>
{
    await using var cmd = db.CreateCommand(
        "UPDATE products SET name = $1, in_stock = $2 WHERE id = $3");
    cmd.Parameters.AddWithValue(input.Name);
    cmd.Parameters.AddWithValue(input.InStock);
    cmd.Parameters.AddWithValue(id);
    var rows = await cmd.ExecuteNonQueryAsync();
    return rows == 0 ? Results.NotFound() : Results.Ok(new ProductItem(id, input.Name, input.InStock));
});

app.MapDelete("/products/{id:int}", async (int id, NpgsqlDataSource db) =>
{
    await using var cmd = db.CreateCommand("DELETE FROM products WHERE id = $1");
    cmd.Parameters.AddWithValue(id);
    var rows = await cmd.ExecuteNonQueryAsync();
    return rows == 0 ? Results.NotFound() : Results.NoContent();
});

app.Run();
return 0;

record ProductItem(int Id, string Name, bool InStock);
record ProductInput(string Name, bool InStock);
