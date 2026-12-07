using AffiliateMessages.Models;
using AffiliateMessages.Services;

namespace AffiliateMessages.Tests.Services;

public class MessageFileReaderTests
{
    [Fact]
    public void ReadPreservesOrderTextLinksAndEmbeddedLineBreaks()
    {
        var path = CreateTemporaryPath();
        var firstMessage = string.Join(Environment.NewLine, "Oferta", "R$ 10,00", "https://example.test/a");
        var secondMessage = string.Join(Environment.NewLine, "Segunda oferta", "https://example.test/b");

        try
        {
            File.WriteAllText(
                path,
                $"{firstMessage}{Environment.NewLine}===================={Environment.NewLine}===================={Environment.NewLine}{secondMessage}");

            var messages = new MessageFileReader().Read(path, "====================");

            Assert.Equal(
                new[]
                {
                    new OutboundMessage(1, firstMessage),
                    new OutboundMessage(2, secondMessage)
                },
                messages);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadRejectsMissingFile()
    {
        var path = CreateTemporaryPath();

        Assert.Throws<FileNotFoundException>(
            () => new MessageFileReader().Read(path, "===================="));
    }

    [Fact]
    public void ReadRejectsEmptyFile()
    {
        var path = CreateTemporaryPath();

        try
        {
            File.WriteAllText(path, string.Empty);

            Assert.Throws<InvalidDataException>(
                () => new MessageFileReader().Read(path, "===================="));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string CreateTemporaryPath()
    {
        return Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.messages.txt");
    }
}
