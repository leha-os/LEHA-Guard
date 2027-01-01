using LEHA.Guard.Core.Security;
using Xunit;

namespace LEHA.Guard.Tests;

public sealed class PinHasherTests
{
    [Fact]
    public void HashAndVerify_ValidPin_Succeeds()
    {
        var (hash, salt) = PinHasher.HashPin("279458");
        Assert.NotEqual("279458", hash);
        Assert.True(PinHasher.VerifyPin("279458", hash, salt));
        Assert.False(PinHasher.VerifyPin("000000", hash, salt));
    }

    [Fact]
    public void HashPin_ShortPin_Throws()
    {
        Assert.Throws<ArgumentException>(() => PinHasher.HashPin("123"));
    }
}
