namespace AffiliateMessages.Services;

public interface IRandomSource
{
    int NextInclusive(int minInclusive, int maxInclusive);
}
