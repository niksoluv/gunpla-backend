using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.FluentValidation;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.Sqlite;
using WolverineSqliteApp.Core.Database;
using WolverineSqliteApp.Entities;
using WolverineSqliteApp.Features.Requests;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthorization();
builder.Services.AddAuthentication();

builder.Services.AddWolverineHttp();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddStackExchangeRedisCache(options => {
    options.Configuration = "localhost:6379";
});
// Register the base implementation
builder.Services.AddScoped<IRequestQuery, RequestQuery>();

// Wrap it with the Decorator
builder.Services.Decorate<IRequestQuery, CachedRequestQuery>();
var connectionString = "Data Source=todo.db";
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));
// Using Weasel to make sure the items table exists

builder.Host.UseWolverine(opts =>
{
    opts.PersistMessagesWithSqlite(connectionString);
    opts.UseEntityFrameworkCoreTransactions();
    opts.UseFluentValidation();
});


var app = builder.Build();

app.MapWolverineEndpoints(opts =>
{
    // This transforms FluentValidation failures into 400 Bad Request ProblemDetails
    opts.UseFluentValidationProblemDetailMiddleware();
});
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.UseHttpsRedirection();

app.UseAuthorization();

app.UseRequestTiming();



app.Run();
