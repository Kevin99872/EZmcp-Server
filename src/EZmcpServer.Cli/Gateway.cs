using System.Security.Cryptography;
using System.Text;
using EZmcpServer.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

namespace EZmcpServer.Cli;

/// <summary>The only door clients use: checks the key and forwards the OpenAI API to the local model server.
/// Management routes such as ollama's /api/pull and /api/delete are never forwarded.</summary>
static class Gateway
{
    static readonly string[] Allowed = { "/v1/models", "/v1/chat/completions", "/v1/completions", "/v1/embeddings", "/v1/responses" };

    public static async Task<int> RunAsync(int port, string listen, string target)
    {
        if (listen is not ("127.0.0.1" or "0.0.0.0") || !Uri.TryCreate(target, UriKind.Absolute, out var upstream) || upstream.Scheme is not ("http" or "https"))
        {
            Console.Error.WriteLine("ezmcp gateway [--port 8787] [--listen 127.0.0.1|0.0.0.0] [--target http://127.0.0.1:11434]");
            return 2;
        }
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(Deploy.Key()));
        var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://{listen}:{port}");
        var app = builder.Build();

        app.Run(async context =>
        {
            var req = context.Request;
            var auth = req.Headers.Authorization.ToString();
            var given = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth[7..].Trim() : "";
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(given)), expected))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            var path = req.Path.Value ?? "";
            if (!Allowed.Contains(path) || req.Method is not ("GET" or "POST"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            using var message = new HttpRequestMessage(new HttpMethod(req.Method), new Uri(upstream, path + req.QueryString));
            if (req.Method == "POST")
            {
                message.Content = new StreamContent(req.Body);
                if (req.ContentType != null) message.Content.Headers.TryAddWithoutValidation("Content-Type", req.ContentType);
            }
            try
            {
                using var reply = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
                context.Response.StatusCode = (int)reply.StatusCode;
                context.Response.ContentType = reply.Content.Headers.ContentType?.ToString();
                context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
                // pass streamed tokens on as they arrive
                await using var body = await reply.Content.ReadAsStreamAsync(context.RequestAborted);
                var buffer = new byte[8192];
                int n;
                while ((n = await body.ReadAsync(buffer, context.RequestAborted)) > 0)
                {
                    await context.Response.Body.WriteAsync(buffer.AsMemory(0, n), context.RequestAborted);
                    await context.Response.Body.FlushAsync(context.RequestAborted);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                // once streaming has begun the status cannot change any more
                if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status502BadGateway;
            }
            catch (OperationCanceledException) { /* the client went away */ }
        });

        Console.WriteLine($"gateway {listen}:{port} -> {upstream}  (Ctrl+C to stop)");
        await app.RunAsync();
        return 0;
    }
}
