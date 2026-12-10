using PublicWeb.Seo;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.Configure<SeoOptions>(builder.Configuration.GetSection(SeoOptions.SectionName));
builder.Services.Configure<Web3FormsOptions>(builder.Configuration.GetSection(Web3FormsOptions.SectionName));
builder.Services.AddSingleton<SeoUrlBuilder>();
builder.Services.AddSingleton<OgShareImageGenerator>();
builder.Services.AddScoped<SitemapDocumentService>();

builder.Services.AddHttpClient("BackendApi", client =>
{
    var baseUrl = builder.Configuration["BackendApi:BaseUrl"] ?? "http://127.0.0.1:5001/api/public/";
    if (!baseUrl.EndsWith('/'))
        baseUrl += "/";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);

    var hostHeader = builder.Configuration["BackendApi:HostHeader"];
    if (!string.IsNullOrWhiteSpace(hostHeader))
        client.DefaultRequestHeaders.Host = hostHeader;
});

builder.Services.AddHttpClient("PredictionsApi", client =>
{
    var baseUrl = builder.Configuration["PredictionsApi:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl))
        baseUrl = builder.Configuration["BackendApi:BaseUrl"] ?? "http://127.0.0.1:5001/api/public/";
    if (!baseUrl.EndsWith('/'))
        baseUrl += "/";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Optional override while the public champions API is not deployed yet.
builder.Services.AddHttpClient("ChampionsApi", client =>
{
    var baseUrl = builder.Configuration["ChampionsApi:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl))
        baseUrl = builder.Configuration["BackendApi:BaseUrl"] ?? "http://127.0.0.1:5001/api/public/";
    if (!baseUrl.EndsWith('/'))
        baseUrl += "/";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(30);

    var hostHeader = builder.Configuration["ChampionsApi:HostHeader"];
    if (string.IsNullOrWhiteSpace(hostHeader))
        hostHeader = builder.Configuration["BackendApi:HostHeader"];
    if (!string.IsNullOrWhiteSpace(hostHeader))
        client.DefaultRequestHeaders.Host = hostHeader;
});

builder.Services.AddScoped<PublicWeb.Services.Public.LeaguePublicService>();
builder.Services.AddScoped<PublicWeb.Services.Public.TeamPublicService>();
builder.Services.AddScoped<PublicWeb.Services.Public.MatchPublicService>();
builder.Services.AddScoped<PublicWeb.Services.Public.MatchPreviewService>();
builder.Services.AddScoped<PublicWeb.Services.Public.ProfessionalFootballPublicService>();

var app = builder.Build();

var pathBase = app.Configuration["PublicWeb:PathBase"];
if (!string.IsNullOrWhiteSpace(pathBase))
{
    app.UsePathBase(pathBase);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<CanonicalPathMiddleware>();
app.UseRouting();

app.UseAuthorization();

// Unknown routes (/admin, typos, etc.) → friendly “seguimos creciendo” page.
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

public partial class Program { }
