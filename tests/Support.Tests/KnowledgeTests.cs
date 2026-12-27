using AI.Service;
using Xunit;

namespace Support.Tests;

public class KnowledgeTests
{
    [Fact]
    public void ChunkSplitsAndTrimsText()
    {
        var chunks = KnowledgeStore.Chunk("abcdef", 3).ToArray();
        Assert.Equal(new[] { "abc", "def" }, chunks);
    }

    [Fact]
    public void EmptyTextProducesNoChunks() =>
        Assert.Empty(KnowledgeStore.Chunk("   "));

    [Fact]
    public void InvalidChunkSizeIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => KnowledgeStore.Chunk("text", 0).ToArray());
}
