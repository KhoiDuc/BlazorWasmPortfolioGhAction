using BlazorWasmPortfolioGhAction.Services;
using Xunit;

public class HtmlSanitizerServiceTests
{
    private static readonly HtmlSanitizerService S = new();

    [Theory]
    [InlineData("<script>alert(1)</script><p>ok</p>", "<p>ok</p>")]
    [InlineData("<p onclick=\"x()\">a</p>", "<p>a</p>")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>", "<a>x</a>")]
    [InlineData("<a href=\"java&#9;script:alert(1)\">x</a>", "<a>x</a>")]
    [InlineData("<img src=\"data:text/html;base64,AAAA\">", "<img>")]
    [InlineData("<iframe src=\"https://e.com\"></iframe>t", "t")]
    [InlineData("<font>t</font>", "t")]
    public void Strips_dangerous(string input, string expected) => Assert.Equal(expected, S.Sanitize(input));

    [Fact]
    public void Keeps_safe_link_and_adds_rel()
    {
        var o = S.Sanitize("<a href=\"https://e.com\" target=\"_blank\">x</a>");
        Assert.Contains("href=\"https://e.com\"", o);
        Assert.Contains("rel=\"noopener noreferrer\"", o);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Empty_returns_empty(string? input) => Assert.Equal(string.Empty, S.Sanitize(input));
}
