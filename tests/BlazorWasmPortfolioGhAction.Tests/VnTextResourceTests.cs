using System.Xml.Linq;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Microsoft.Extensions.Localization;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

/// <summary>
/// Runs VnText against the real resource strings of both languages, so a rule whose captured groups
/// do not satisfy the resource placeholders fails here instead of throwing on the page
/// (that crash shipped once: Format_IndexOutOfRange on the trade-score tab).
/// </summary>
public class VnTextResourceTests
{
    [Theory]
    [InlineData("vn", "Khoảng cách SL 3.0%: 3/3", "Khoảng cách SL 3.0%: 3/3")]
    [InlineData("en", "Khoảng cách SL 3.0%: 3/3", "SL distance 3.0%: 3/3")]
    [InlineData("vn", "Ngành Ngân hàng RS +2.9%: 6/10", "Ngành Ngân hàng RS +2.9%: 6/10")]
    [InlineData("en", "Ngành Ngân hàng RS +2.9%: 6/10", "Sector Ngân hàng RS +2.9%: 6/10")]
    [InlineData("vn", "Ngành Ngân hàng RS -1.5%: 4/10", "Ngành Ngân hàng RS -1.5%: 4/10")]
    [InlineData("vn", "TCBS cung cầu 1.25, NN ròng -120000: -1", "TCBS cung cầu 1.25, NN ròng -120000: -1")]
    [InlineData("en", "TCBS cung cầu 1.25, NN ròng -120000: -1", "TCBS supply/demand 1.25, net foreign -120000: -1")]
    [InlineData("vn", "SLong 2.10 > 1.5", "SLong 2.10 > 1.5")]
    [InlineData("vn", "SLong 2.10 > 1.00 (10 phiên trước)", "SLong 2.10 > 1.00 (10 phiên trước)")]
    [InlineData("en", "SLong 2.10 > 1.00 (10 phiên trước)", "SLong 2.10 > 1.00 (10 sessions ago)")]
    [InlineData("vn", "Score -0.30 > 0", "Score -0.30 > 0")]
    [InlineData("vn", "Maker -0.50 > -1", "Maker -0.50 > -1")]
    [InlineData("vn", "Close 125.00 > SMA20 120.00", "Close 125.00 > SMA20 120.00")]
    [InlineData("en", "Close 125.00 > SMA20 120.00", "Close 125.00 > SMA20 120.00")]
    [InlineData("vn", "Cung cầu 1.20 · NN -5000", "Cung cầu 1.20 · NN -5000")]
    [InlineData("en", "Cung cầu 1.20 · NN -5000", "Supply/demand 1.20 · foreign -5000")]
    [InlineData("vn", "Trend: 2/10", "Xu hướng: 2/10")]
    [InlineData("en", "Trend: 2/10", "Trend: 2/10")]
    [InlineData("vn", "RSI 62.3: 6/6", "RSI: 6/6")]
    [InlineData("en", "Vol xTB 1.4: 2/6", "Vol x avg: 2/6")]
    [InlineData("vn", "Thanh khoản TB20: 3/3", "Thanh khoản TB20: 3/3")]
    [InlineData("vn", "Râu dưới dài — long", "Râu dưới dài — long")]
    [InlineData("en", "Râu dưới dài — long", "Long lower wick — long")]
    [InlineData("en", "Thiếu lịch sử", "Missing history")]
    [InlineData("vn", "Thiếu lịch sử", "Thiếu lịch sử")]
    public void TranslatesWithRealResources(string lang, string input, string expected)
    {
        var L = new ResxLocalizer(lang);

        Assert.Equal(expected, VnText.T(L, input));
    }

    /// <summary>Foreign net flow of −1,234,567 is formatted "N0", i.e. with group separators.</summary>
    [Fact]
    public void TcbsFlowNoteWithGroupedNegativeNumberIsTranslated()
    {
        var note = $"TCBS cung cầu {1.25.ToString("N2")}, NN ròng {(-1234567).ToString("N0")}: {(0).ToString("+#;-#;0")}";

        Assert.Equal($"TCBS supply/demand 1.25, net foreign {(-1234567).ToString("N0")}: 0", VnText.T(new ResxLocalizer("en"), note));
    }

    /// <summary>
    /// When TCBS returns no data the service writes "—" placeholders; the labels are still translated
    /// and the dashes are kept as they are.
    /// </summary>
    [Theory]
    [InlineData("vn", "TCBS cung cầu —, NN ròng —: 0", "TCBS cung cầu —, NN ròng —: 0")]
    [InlineData("en", "TCBS cung cầu —, NN ròng —: 0", "TCBS supply/demand —, net foreign —: 0")]
    [InlineData("en", "TCBS cung cầu 1.25, NN ròng -1,234,567: -1", "TCBS supply/demand 1.25, net foreign -1,234,567: -1")]
    public void TcbsNoteKeepsPlaceholderDashes(string lang, string input, string expected) =>
        Assert.Equal(expected, VnText.T(new ResxLocalizer(lang), input));

    /// <summary>Unmatched text must come back unchanged, never throw.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("P/E 12.5: 8/10")]
    public void UnmatchedTextPassesThrough(string input) =>
        Assert.Equal(input, VnText.T(new ResxLocalizer("en"), input));

    private sealed class ResxLocalizer : IStringLocalizer<SharedResources>
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Cache = new();
        private readonly string _lang;

        public ResxLocalizer(string lang) => _lang = lang;

        public LocalizedString this[string name] => new(name, Table()[name], true);

        public LocalizedString this[string name, params object[] args] =>
            new(name, string.Format(Table()[name], args), true);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeAncestors) =>
            Table().Select(kv => new LocalizedString(kv.Key, kv.Value, true));

        private Dictionary<string, string> Table()
        {
            if (Cache.TryGetValue(_lang, out var t)) return t;
            var file = _lang == "en" ? "SharedResources.en.resx" : "SharedResources.resx";
            // tests/<proj>/bin/<config>/<tfm> -> repo root
            var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Resources", file);
            t = XDocument.Load(path).Root!.Elements("data")
                .GroupBy(d => (string)d.Attribute("name")!)
                .ToDictionary(g => g.Key, g => (string)g.Last().Element("value")!);
            Cache[_lang] = t;
            return t;
        }
    }
}
