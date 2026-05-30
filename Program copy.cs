using System.Diagnostics;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using JasperFx;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.Extensions.Options;
using OpenTelemetry.Instrumentation.AspNetCore;
using Scalar.AspNetCore;
using URC.API.Data.Cache;
using URC.API.Data.Dataverse;
using URC.API.Data.FileStorage;
using URC.API.Features.Cart;
using URC.API.Features.Checkout;
using URC.API.Features.BonusReparations;
using URC.API.Features.Common;
using URC.API.Features.Common.Exceptions;
using URC.API.Features.Common.Multitenancy;
using URC.API.Features.GarmentCatalog;
using URC.API.Features.RepairCatalog;
using URC.API.Features.RepairItems;
using URC.API.Features.ShippingRates;
using Wolverine;
using Wolverine.FluentValidation;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// Add Key Vault configuration (if defined)
var keyVaultName = builder.Configuration["KeyVault:VaultName"];
if (!string.IsNullOrEmpty(keyVaultName))
{
    var keyVaultUri = new Uri($"https://{keyVaultName}.vault.azure.net/");

    // Use managed identity in Azure
    builder.Configuration.AddAzureKeyVault(
        keyVaultUri,
        new DefaultAzureCredential(),
        new AzureKeyVaultConfigurationOptions
        {
            ReloadInterval = TimeSpan.FromHours(1) // Refresh secrets periodically
        });
}

// Add CORS for local development
builder.Services.AddCors(options =>
{
    options.AddPolicy("DevCorsPolicy", policy =>
    {
        policy.WithOrigins(
            "http://localhost:5173",
            "http://127.0.0.1:5173"
        )
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

builder.Services.AddLogging(logging =>
{
    logging.ClearProviders(); // Remove default providers if needed
    if (builder.Environment.IsDevelopment())
    {
        logging.AddConsole();
        logging.AddDebug();
    }
});

builder.Services.Configure<OpenTelemetry.Logs.OpenTelemetryLoggerOptions>(opts =>
{
    opts.IncludeScopes = true;
    opts.ParseStateValues = true;
});

builder.Services.AddDataverseServiceClient(builder.Configuration.GetConnectionString("Dataverse")!);
builder.Services.AddFileStorage(builder.Configuration.GetConnectionString("BlobStorage")!);
builder.Services.AddMemoryCache();

builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection(CacheOptions.ConfigKey));
builder.Services.Configure<CacheAdminOptions>(builder.Configuration.GetSection(CacheAdminOptions.ConfigKey));
builder.Services.Configure<ApimGatewayOptions>(builder.Configuration.GetSection(ApimGatewayOptions.ConfigKey));
builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection(StripeOptions.ConfigKey));
builder.Services.Configure<BlobStorageOptions>(builder.Configuration.GetSection(BlobStorageOptions.ConfigKey));

builder.Services.AddWolverineHttp();

// Enable Azure Monitor OpenTelemetry only when connection string is present
var appInsightsConn = builder.Configuration["AzureMonitor:ConnectionString"];
if (!string.IsNullOrWhiteSpace(appInsightsConn))
{
    builder.Services
        .AddOpenTelemetry()
        .WithTracing(tracing =>
            tracing
                .AddSource("Wolverine")
                .AddProcessor(new TenantBaggageSpanProcessor())
        )
        .WithMetrics(m => m.AddMeter("Wolverine"))
        .UseAzureMonitor(options => { options.ConnectionString = appInsightsConn; });

    // Stamp tenant id on request spans and propagate via baggage for child spans
    builder.Services.Configure<AspNetCoreTraceInstrumentationOptions>(opts =>
    {
        opts.EnrichWithHttpRequest = (activity, httpRequest) =>
        {
            if (httpRequest.Headers.TryGetValue("urc-tenant", out var values))
            {
                var tenantId = values.ToString();
                activity.SetTag("tenant.id", tenantId);
                activity.AddBaggage("tenant.id", tenantId);
            }
        };
    });
}

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Path}";
        context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<AddCustomHeaderDocumentTransformer>();
    options.WithCustomModelNames();
});

builder.Services.AddScoped<DataverseTenantStore>();
builder.Services.AddScoped<ITenantInfoStore>(sp =>
{
    var dataverseTenantStore = sp.GetRequiredService<DataverseTenantStore>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    var options = sp.GetRequiredService<IOptions<CacheOptions>>();
    return new InMemoryCachingTenantStore(dataverseTenantStore, cache, options);
});

builder.Services.AddSingleton<ICartStore, InMemoryCartStore>();
builder.Services.AddScoped<ICartPricingService, CartPricingService>();
builder.Services.AddScoped<IOrderStore, DataverseOrderStore>();
builder.Services.AddScoped<IStripeService, StripeService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IBonusReparationStore, DataverseBonusReparationStore>();

builder.Services.AddScoped<IRepairServiceCatalogDataStore, DataverseRepairServiceCatalogStore>();

builder.Services.AddScoped<IRepairServiceCatalogStore>(sp =>
{
    var dataverseRepairCatalogStore = sp.GetRequiredService<IRepairServiceCatalogDataStore>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    var options = sp.GetRequiredService<IOptions<CacheOptions>>();
    var logger = sp.GetRequiredService<ILogger<InMemoryCachingRepairServiceCatalogStore>>();
    return new InMemoryCachingRepairServiceCatalogStore(dataverseRepairCatalogStore, cache, options, logger);
});

builder.Services.AddScoped<DataverseGarmentCatalogStore>();
builder.Services.AddScoped<IGarmentCatalogStore>(sp =>
{
    var dataverseGarmentCatalogStore = sp.GetRequiredService<DataverseGarmentCatalogStore>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    var options = sp.GetRequiredService<IOptions<CacheOptions>>();
    var logger = sp.GetRequiredService<ILogger<InMemoryCachingGarmentCatalogStore>>();
    return new InMemoryCachingGarmentCatalogStore(dataverseGarmentCatalogStore, cache, options, logger);
});

builder.Services.AddScoped<IRepairItemStore, DataverseRepairItemStore>();

builder.Services.AddScoped<IShippingRateService, DataverseShippingRateService>();

builder.Host.UseWolverine(opts =>
{
    opts.UseFluentValidation();
    opts.Policies.LogMessageStarting(LogLevel.Information);

    // https://wolverinefx.net/guide/messaging/transports/local.html#conventional-local-messaging
    opts.Policies.ConfigureConventionalLocalRouting();
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseCors("DevCorsPolicy");
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapDevCacheEndpoints();
}

app.MapWolverineEndpoints(opts =>
{
    opts.WarmUpRoutes = RouteWarmup.Eager;

    opts.TenantId.IsRequestHeaderValue("urc-tenant");
    opts.TenantId.AssertExists();
    opts.AddMiddleware(typeof(ApimGatewayKeyMiddleware),
        chain => chain.HasAttribute<ApimProtectedAttribute>());
    opts.AddMiddleware(typeof(TenantContextPropagationMiddleware),
        chain => chain.TenancyMode != TenancyMode.None);
    opts.AddMiddleware(typeof(TenantLoggingScopeMiddleware),
        chain => chain.TenancyMode != TenancyMode.None);

    opts.UseFluentValidationProblemDetailMiddleware();
    opts.ConfigureEndpoints(httpChain =>
    {
        httpChain.Metadata.Finally(endpointBuilder => { endpointBuilder.RemoveStatusCodeResponse(404); });
    });

});

app.UseExceptionHandler(_ => { });

return await app.RunJasperFxCommands(args);
