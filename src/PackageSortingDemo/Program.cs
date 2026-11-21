using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using PackageSortingDemo.Batches;
using PackageSortingDemo.Foundry;
using PackageSortingDemo.Intake;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 64 * 1024 * 1024);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024 * 1024);
builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection("Foundry"));
builder.Services.AddHttpClient<FoundryClient>();
builder.Services.AddSingleton<BatchIntake>();
builder.Services.AddSingleton<BatchStore>();
builder.Services.AddSingleton<BatchProcessor>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAntiforgery();
app.MapGet("/", () => Results.Redirect("/app/"));
app.MapGet("/api/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
    Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken }));
app.MapBatchEndpoints();
app.Run();
