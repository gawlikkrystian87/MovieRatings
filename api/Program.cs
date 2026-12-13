using Api;
using Api.Clients;
using Api.Repositories;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var bookmarkletOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(bookmarkletOrigins)
            .WithMethods("POST", "DELETE")
            .WithHeaders("Content-Type"));
});

var connectionString = builder.Configuration.GetConnectionString("MovieRatings")
    ?? throw new InvalidOperationException("ConnectionStrings:MovieRatings must be configured.");
builder.Services.AddSingleton<NpgsqlDataSource>(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<MovieRatingRepository>();
builder.Services.AddHttpClient<TmdbClient>();

var app = builder.Build();
app.UseCors();

var repository = app.Services.GetRequiredService<MovieRatingRepository>();
await repository.InitializeAsync();

app.MapRatingsEndpoints();
app.MapTmdbEndpoints();

app.Run();
