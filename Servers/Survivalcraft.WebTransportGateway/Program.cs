using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;

AppContext.SetSwitch("Microsoft.AspNetCore.Server.Kestrel.Experimental.WebTransportAndH3Datagrams", true);

GatewayOptions options = GatewayOptions.FromEnvironment();
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(server => {
    server.ListenAnyIP(options.Port, listen => {
        listen.UseHttps(options.CertificatePath, options.CertificatePassword);
        listen.Protocols = HttpProtocols.Http1AndHttp2AndHttp3;
    });
});

WebApplication app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "ok", relay = options.RelayEndpoint.ToString() }));
app.Run(async context => {
    if (!string.Equals(context.Request.Path, "/transport", StringComparison.Ordinal)) {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    IHttpWebTransportFeature feature = context.Features.GetRequiredFeature<IHttpWebTransportFeature>();
    if (!feature.IsWebTransportRequest) {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    if (!string.Equals(context.Request.Headers.Origin, options.AllowedOrigin, StringComparison.Ordinal)) {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    string? roomCode = context.Request.Query["room"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(roomCode)
        || roomCode.Length != 4
        || roomCode.Any(character => !char.IsAsciiLetterOrDigit(character))) {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("缺少 room 参数。", context.RequestAborted);
        return;
    }

    IWebTransportSession session = await feature.AcceptAsync(context.RequestAborted);
    await using RelayWebTransportBridge bridge = new(session, options.RelayEndpoint, roomCode);
    await bridge.RunAsync(context.RequestAborted);
});

await app.RunAsync();
