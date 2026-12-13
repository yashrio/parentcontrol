using ParentControl.Shared.Auth;
using Xunit;

namespace parentcontrol.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Correct_Password_Passes_And_Wrong_Password_Is_Rejected()
    {
        var stored = PasswordHasher.Hash("正确的密码", iterations: 1000);

        Assert.True(PasswordHasher.Verify("正确的密码", stored));
        Assert.False(PasswordHasher.Verify("错误的密码", stored));
        Assert.False(PasswordHasher.Verify(string.Empty, stored));
        Assert.False(PasswordHasher.Verify(null, stored));
    }

    [Fact]
    public void Same_Password_Gets_A_Different_Hash_Each_Time()
    {
        // 每次都带随机盐，所以两张配置文件里的同一条密码看起来也不一样
        var first = PasswordHasher.Hash("same-password", iterations: 1000);
        var second = PasswordHasher.Hash("same-password", iterations: 1000);

        Assert.NotEqual(first, second);
        Assert.StartsWith("pbkdf2-sha256$1000$", first);
        Assert.True(PasswordHasher.Verify("same-password", first));
        Assert.True(PasswordHasher.Verify("same-password", second));
    }

    [Theory]
    // 格式损坏的存储值一律拒绝，不抛异常
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("明文密码")]
    [InlineData("pbkdf2-sha256$1000$AAAA")]
    [InlineData("pbkdf2-sha256$1000$AAAA$BBBB$CCCC")]
    [InlineData("bcrypt$1000$AAAA$BBBB")]
    [InlineData("pbkdf2-sha256$0$AAAA$BBBB")]
    [InlineData("pbkdf2-sha256$abc$AAAA$BBBB")]
    [InlineData("pbkdf2-sha256$1000$不是Base64$BBBB")]
    [InlineData("pbkdf2-sha256$1000$AAAA$")]
    public void Malformed_Stored_Value_Is_Rejected(string? stored)
    {
        Assert.False(PasswordHasher.Verify("any", stored));
    }
}
