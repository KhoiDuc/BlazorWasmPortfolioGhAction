using Blazored.LocalStorage;
using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Localization;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using BlazorWasmPortfolioGhAction.Utils;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Localization;

namespace BlazorWasmPortfolioGhAction.Pages.Trading.Components;

public partial class BrokerWatchlistTable
{
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;
    [Inject] private ILocalStorageService LocalStorage { get; set; } = default!;
    [Inject] private ICultureService CultureService { get; set; } = default!;

    private enum SortColumn
    {
        Symbol,
        Sector,
        Quantity,
        SoldQty,
        Remaining,
        AvgBuy,
        Current,
        PnlPct,
        PnlAmount,
        Stop,
        Target,
        Status
    }

    private enum BrokerCol
    {
        Symbol,
        Sector,
        Buys,
        Quantity,
        SoldQty,
        Remaining,
        AvgBuy,
        Current,
        PnlPct,
        PnlAmount,
        Stop,
        Target,
        Tag,
        Status,
        Note,
        Action
    }

    [Parameter] public BrokerPortfolio Portfolio { get; set; } = new();
    [Parameter] public Dictionary<string, decimal> Quotes { get; set; } = new();
    [Parameter] public string? SelectedSymbol { get; set; }
    [Parameter] public string? SelectedId { get; set; }
    [Parameter] public bool SelectedIsClosed { get; set; }
    [Parameter] public bool PriceBusy { get; set; }
    [Parameter] public IReadOnlyDictionary<string, MoneyFlowSnapshot>? MoneyFlowBySymbol { get; set; }
    [Parameter] public bool MoneyFlowScanned { get; set; }
    [Parameter] public EventCallback<string> OnSelect { get; set; }
    [Parameter] public EventCallback<BrokerPosition> OnSelectClosed { get; set; }
    [Parameter] public EventCallback<string> OnQuickSell { get; set; }

    private string _search = "";
    private string _tagFilter = "";
    private SortColumn _sortColumn = SortColumn.Symbol;
    private bool _sortDesc;
    private int _page = 1;
    private int _pageSize = 10;
    private bool _colToggleOpen;
    private HashSet<BrokerCol> _hiddenCols = new();

    private const string ColStorageKey = "broker-watchlist-hidden-cols";
    private bool _colsCustom;

    private decimal _closedRealized =>
        (Portfolio.ClosedPositions ?? []).Sum(p => p.RealizedPnl ?? 0m);

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var saved = await LocalStorage.GetItemAsync<List<BrokerCol>>(ColStorageKey);
            if (saved is not null)
            {
                _hiddenCols = [.. saved];
                _colsCustom = true;
            }
        }
        catch
        {
            _hiddenCols = [];
        }
    }

    private bool IsColVisible(BrokerCol col)
    {
        var visible = !_hiddenCols.Contains(col);
        return visible;
    }

    private string ColClass(BrokerCol col) => IsColVisible(col) ? "" : "broker-col-hidden";

    private string HiddenColClasses()
    {
        var classes = string.Join(" ", _hiddenCols.Select(c => $"hide-col-{c.ToString().ToLowerInvariant()}"));
        return classes;
    }

    private async Task ToggleCol(BrokerCol col, object? value)
    {
        if (value is bool b && b)
            _hiddenCols.Remove(col);
        else
            _hiddenCols.Add(col);
        await SaveCols();
    }

    private async Task ResetCols()
    {
        _hiddenCols = [];
        _colsCustom = false;
        try { await LocalStorage.RemoveItemAsync(ColStorageKey); }
        catch { /* localStorage unavailable */ }
    }

    private void ToggleColMenu() => _colToggleOpen = !_colToggleOpen;

    private async Task SaveCols()
    {
        _colsCustom = true;
        try { await LocalStorage.SetItemAsync(ColStorageKey, _hiddenCols.ToList()); }
        catch { /* localStorage unavailable */ }
    }

    private IReadOnlyList<string> AllTags =>
        (Portfolio.Positions ?? [])
            .SelectMany(p => p.Tags ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private decimal? Quote(string symbol) =>
        Quotes.TryGetValue(symbol, out var v) ? v : null;

    private IEnumerable<BrokerPosition> GetFilteredPositions()
    {
        var positions = Portfolio.Positions ?? [];
        IEnumerable<BrokerPosition> result = positions;

        if (!string.IsNullOrWhiteSpace(_search))
        {
            var q = _search.Trim();
            result = result.Where(p => MatchesSearch(p, q));
        }

        if (!string.IsNullOrWhiteSpace(_tagFilter))
        {
            var tf = _tagFilter.Trim();
            result = result.Where(p => p.Tags is not null && p.Tags.Contains(tf, StringComparer.OrdinalIgnoreCase));
        }

        return result;
    }

    private bool MatchesSearch(BrokerPosition p, string q)
    {
        if (p.Symbol.Contains(q, StringComparison.OrdinalIgnoreCase))
            return true;
        if (!string.IsNullOrWhiteSpace(p.Sector) && p.Sector.Contains(q, StringComparison.OrdinalIgnoreCase))
            return true;
        if (L[BrokerStatusLabels.Vi(p.Status)].Value.Contains(q, StringComparison.OrdinalIgnoreCase))
            return true;

        var note = DisplayLatestNote(p);
        if (!note.Equals("—", StringComparison.Ordinal) && note.Contains(q, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var lot in p.Buys)
        {
            if (!string.IsNullOrWhiteSpace(lot.Note) && lot.Note.Contains(q, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private IOrderedEnumerable<BrokerPosition> GetSortedPositions(IReadOnlyList<BrokerPosition> rows)
    {
        IEnumerable<BrokerPosition> source = rows;

        return _sortColumn switch
        {
            SortColumn.Sector => OrderBy(source, p => p.Sector ?? "", StringComparer.OrdinalIgnoreCase),
            SortColumn.Quantity => OrderBy(source, p => p.TotalQuantity),
            SortColumn.SoldQty => OrderBy(source, p => p.SoldQuantity),
            SortColumn.Remaining => OrderBy(source, p => p.RemainingQuantity),
            SortColumn.AvgBuy => OrderBy(source, p => p.AvgBuy),
            SortColumn.Current => OrderBy(source, p => Quote(p.Symbol)),
            SortColumn.PnlPct => OrderBy(source, p => p.PnlPct(Quote(p.Symbol))),
            SortColumn.PnlAmount => OrderBy(source, p => p.PnlAmount(Quote(p.Symbol))),
            SortColumn.Stop => OrderBy(source, p => p.StopLoss ?? decimal.MaxValue),
            SortColumn.Target => OrderBy(source, p => p.TargetPrice ?? decimal.MaxValue),
            SortColumn.Status => OrderBy(source, p => (int)p.Status),
            _ => OrderBy(source, p => p.Symbol, StringComparer.OrdinalIgnoreCase)
        };
    }

    private IOrderedEnumerable<BrokerPosition> OrderBy<T>(
        IEnumerable<BrokerPosition> source,
        Func<BrokerPosition, T> key,
        IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        return _sortDesc
            ? source.OrderByDescending(key, comparer)
            : source.OrderBy(key, comparer);
    }

    private static List<BrokerPosition> GetPageRows(IEnumerable<BrokerPosition> sorted, int pageSize, int page)
    {
        var list = sorted.ToList();
        if (pageSize <= 0 || pageSize >= list.Count)
            return list;

        var skip = Math.Max(0, (page - 1) * pageSize);
        return list.Skip(skip).Take(pageSize).ToList();
    }

    private string SortAria(SortColumn column)
    {
        if (_sortColumn != column) return "none";
        return _sortDesc ? "descending" : "ascending";
    }

    private void OnSortKeydown(KeyboardEventArgs e, SortColumn column)
    {
        if (e.Key is "Enter" or " ")
            ToggleSort(column);
    }

    private void OnRowKeydown(KeyboardEventArgs e, string symbol)
    {
        if (e.Key is "Enter" or " ")
            _ = OnSelect.InvokeAsync(symbol);
    }

    private void OnRowKeydownClosed(KeyboardEventArgs e, BrokerPosition position)
    {
        if (e.Key is "Enter" or " ")
            _ = OnSelectClosed.InvokeAsync(position);
    }


    private void ToggleSort(SortColumn column)
    {
        if (_sortColumn == column)
            _sortDesc = !_sortDesc;
        else
        {
            _sortColumn = column;
            _sortDesc = column is SortColumn.PnlPct or SortColumn.PnlAmount or SortColumn.Current;
        }

        ResetPage();
    }

    private string SortClass(SortColumn column) =>
        _sortColumn == column ? "broker-dt-sorted" : "";

    private MarkupString SortIcon(SortColumn column)
    {
        if (_sortColumn != column)
            return new MarkupString("");

        return new MarkupString(_sortDesc
            ? "<span class=\"broker-dt-sort-icon\" aria-hidden=\"true\">▼</span>"
            : "<span class=\"broker-dt-sort-icon\" aria-hidden=\"true\">▲</span>");
    }

    private void ResetPage() => _page = 1;

    private void ClearSearch()
    {
        _search = "";
        ResetPage();
    }

    private void PrevPage()
    {
        if (_page > 1) _page--;
    }

    private void NextPage() => _page++;

    private static string DisplaySector(string sector) =>
        string.IsNullOrWhiteSpace(sector) ? "—" : sector;

    private bool TryGetMoneyFlow(string symbol, out MoneyFlowSnapshot snap)
    {
        snap = null!;
        if (MoneyFlowBySymbol is not null
            && MoneyFlowBySymbol.TryGetValue(symbol, out var found)
            && found.HasData)
        {
            snap = found;
            return true;
        }

        return false;
    }

    private string MoneyFlowUrl(string symbol)
    {
        var path = CulturePath.Combine(CultureService.UrlLang, "trading/vndesk");
        return QueryHelpers.AddQueryString(path, new Dictionary<string, string?>
        {
            ["group"] = "vn",
            ["tab"] = "screen",
            ["screen"] = "flow",
            ["symbol"] = symbol.Trim().ToUpperInvariant()
        });
    }

    private static string LotLabel(BrokerLot lot, int index)
    {
        var price = lot.Price.ToString("N2");
        return lot.Quantity is > 0
            ? $"L{index} {price} ×{BrokerFormat.Quantity(lot.Quantity)}"
            : $"L{index} {price}";
    }

    private static string LotTitle(BrokerLot lot)
    {
        var parts = new List<string> { lot.BoughtAt.ToString("d"), $"@{lot.Price:N2}" };
        if (lot.Quantity is > 0) parts.Add($"KL {BrokerFormat.Quantity(lot.Quantity)}");
        if (lot.StopLoss is > 0) parts.Add($"SL {lot.StopLoss:N2}");
        if (lot.TargetPrice is > 0) parts.Add($"TP {lot.TargetPrice:N2}");
        if (!string.IsNullOrWhiteSpace(lot.Note)) parts.Add(lot.Note);
        return string.Join(" · ", parts);
    }

    private static string DisplayLatestNote(BrokerPosition p)
    {
        var lotNote = p.Buys.OrderByDescending(b => b.BoughtAt).FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Note))?.Note;
        var timeline = p.LatestNote?.Text;
        var text = lotNote ?? timeline;
        return string.IsNullOrWhiteSpace(text) ? "—" : TextUtils.Truncate(text, 48);
    }
}
