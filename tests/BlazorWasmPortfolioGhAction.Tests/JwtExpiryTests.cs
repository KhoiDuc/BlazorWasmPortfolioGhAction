using System.Text;
using BlazorWasmPortfolioGhAction.Services.Auth;
using Xunit;

public class JwtExpiryTests
{
    private static string Jwt(string payloadJson) =>
        "h." + Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".s";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_000_000);

    [Fact] public void Past_exp_is_expired() => Assert.True(JwtExpiry.IsExpired(Jwt("{\"exp\":999999}"), Now));
    [Fact] public void Future_exp_is_valid() => Assert.False(JwtExpiry.IsExpired(Jwt("{\"exp\":1000001}"), Now));
    [Fact] public void String_exp_is_parsed() => Assert.True(JwtExpiry.IsExpired(Jwt("{\"exp\":\"5\"}"), Now));
    [Fact] public void Missing_exp_is_valid() => Assert.False(JwtExpiry.IsExpired(Jwt("{\"sub\":\"a\"}"), Now));
    [Fact] public void Zero_exp_is_expired() => Assert.True(JwtExpiry.IsExpired(Jwt("{\"exp\":0}"), Now));
    [Theory]
    [InlineData("garbage")]
    [InlineData("a.!!!.c")]
    public void Malformed_is_expired(string t) => Assert.True(JwtExpiry.IsExpired(t, Now));
}
