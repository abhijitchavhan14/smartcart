using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);
builder.Services.AddOcelot();

builder.Services.AddCors(options =>
    options.AddPolicy("AllowFrontend",
        p => p.WithOrigins("http://localhost:3000")
               .AllowAnyHeader()
               .AllowAnyMethod()));

var app = builder.Build();
app.UseCors("AllowFrontend");
app.Use(async (context, next) =>
{
    if (!context.Request.Headers.ContainsKey("X-Client-Id"))
    {
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        context.Request.Headers["X-Client-Id"] = clientIp;
    }
    await next();
});

await app.UseOcelot();
app.Run();