using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public interface IMessageSender
{
    Task<SendAttempt> SendAsync(
        OutboundMessage message,
        string destination,
        CancellationToken cancellationToken);
}
