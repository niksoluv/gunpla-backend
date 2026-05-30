using Microsoft.Extensions.Logging;
using PingPong;
using System.Net.NetworkInformation;
using Wolverine;

namespace Ponger;

public class PingHandler
{
    public ValueTask Handle(PingPong.Ping ping, ILogger<PingHandler> logger, IMessageContext context)
    {
        logger.LogInformation("Got Ping #{Number}", ping.Number);
        return context.RespondToSenderAsync(new Pong { Number = ping.Number });
    }
}