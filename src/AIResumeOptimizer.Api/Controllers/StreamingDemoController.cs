using System.ClientModel;
using System.Runtime.CompilerServices;
using AIResumeOptimizer.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace AIResumeOptimizer.Api.Controllers;

/// <summary>
/// Streaming is first-class in <see cref="IChatClient.CompleteStreamingAsync"/> (Microsoft.Extensions.AI).
/// This endpoint demonstrates cancellation, partial delivery, and client disconnect handling.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class StreamingDemoController(IOptions<OllamaOpenAiOptions> options) : ControllerBase
{
    [HttpPost("chat")]
    public async IAsyncEnumerable<string> StreamAsync(
        [FromBody] string prompt,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var opt = options.Value;
        var client = new OpenAIClient(
            new ApiKeyCredential(opt.ApiKey),
            new OpenAIClientOptions { Endpoint = new Uri(opt.Endpoint.TrimEnd('/')) });
        IChatClient chat = client.GetChatClient(opt.ChatModel).AsIChatClient();

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, "You are concise. Stream plain text tokens."),
            new(ChatRole.User, prompt)
        };

        await foreach (var update in chat.GetStreamingResponseAsync(messages, cancellationToken: cancellationToken)
                           .ConfigureAwait(false))
        {
            if (!string.IsNullOrEmpty(update.Text))
                yield return update.Text;
        }
    }
}
