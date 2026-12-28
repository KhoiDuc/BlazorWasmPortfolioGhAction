using System.Text.Json.Serialization;
using BlazorWasmPortfolioGhAction.Services.Trading;

namespace BlazorWasmPortfolioGhAction.Models.Trading.Broker;

public enum BrokerPositionStatus
{
    ChuaQuyet,
    ChoMua,
    NamGiu,
    CatLo,
    ChotLoi,
    BoTheoDoi,
    DaDong
}

public enum BrokerNoteKind
{
    Broker,
    Self
}

public enum CashFlowKind
{
    Buy,
    Sell,
    Fee,
    Tax,
    Dividend
}

public class BrokerPortfolio
{
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public List<BrokerPosition> Positions { get; set; } = [];
    public List<BrokerPosition> ClosedPositions { get; set; } = [];
}

public class BrokerPosition
{
    public string? Id { get; set; }
    public string Symbol { get; set; } = "";
    public string Sector { get; set; } = "";
    public BrokerPositionStatus Status { get; set; } = BrokerPositionStatus.ChuaQuyet;
    public decimal? StopLoss { get; set; }
    public BrokerLevelInputMode? StopLossMode { get; set; }
    public decimal? StopLossInput { get; set; }
    public decimal? TargetPrice { get; set; }
    public BrokerLevelInputMode? TargetPriceMode { get; set; }
    public decimal? TargetPriceInput { get; set; }
    public decimal? WeightPct { get; set; }
    public decimal? EntryLow { get; set; }
    public decimal? EntryHigh { get; set; }
    public string? RecommendationText { get; set; }
    public List<BrokerLot> Buys { get; set; } = [];
    public List<BrokerSell> Sells { get; set; } = [];
    public List<BrokerNote> Notes { get; set; } = [];
    public List<BrokerDividend> Dividends { get; set; } = [];
    public List<string> Tags { get; set; } = [];

    [JsonIgnore]
    public decimal? TotalQuantity
    {
        get
        {
            var qty = Buys.Where(b => b.Quantity is > 0).Sum(b => b.Quantity!.Value);
            return qty > 0 ? qty : null;
        }
    }

    [JsonIgnore]
    public decimal? SoldQuantity
    {
        get
        {
            var qty = Sells.Where(s => s.Quantity is > 0).Sum(s => s.Quantity!.Value);
            return qty > 0 ? qty : null;
        }
    }

    [JsonIgnore]
    public decimal? RemainingQuantity
    {
        get
        {
            var rem = (TotalQuantity ?? 0m) - (SoldQuantity ?? 0m);
            return rem > 0 ? rem : 0m;
        }
    }

    [JsonIgnore]
    public decimal SellableQuantity
    {
        get
        {
            var lots = Buys.Where(b => b.Quantity is > 0).Select(b => (b.BoughtAt, b.Quantity!.Value));
            return VnMarketRules.SellableQuantity(lots, SoldQuantity ?? 0m, DateTime.Now);
        }
    }

    [JsonIgnore]
    public decimal PendingQuantity
    {
        get
        {
            var lots = Buys.Where(b => b.Quantity is > 0).Select(b => (b.BoughtAt, b.Quantity!.Value));
            return VnMarketRules.PendingQuantity(lots, DateTime.Now);
        }
    }

    [JsonIgnore]
    public decimal? CostBasis
    {
        get
        {
            var withQty = Buys.Where(b => b.Price > 0 && b.Quantity is > 0).ToList();
            if (withQty.Count == 0) return null;
            return withQty.Sum(b => BrokerMoney.PositionValueVnd(b.Price, b.Quantity!.Value) + (b.Fee ?? 0m));
        }
    }

    [JsonIgnore]
    public decimal? RemainingCostBasis
    {
        get
        {
            var lots = Buys.Where(b => b.Price > 0 && b.Quantity is > 0)
                           .OrderBy(b => b.BoughtAt).ThenBy(b => b.Id)
                           .Select(b => (UnitCost: BrokerMoney.PositionValueVnd(b.Price, 1m) + (b.Fee ?? 0m) / b.Quantity!.Value,
                                         Qty: b.Quantity!.Value))
                           .ToList();
            var sold = SoldQuantity ?? 0m;
            decimal remainingCost = 0m;
            foreach (var lot in lots)
            {
                var consumed = Math.Min(sold, lot.Qty);
                sold -= consumed;
                remainingCost += (lot.Qty - consumed) * lot.UnitCost;
            }
            return remainingCost > 0 ? remainingCost : null;
        }
    }

    [JsonIgnore]
    public bool HasPartialQtyLots
    {
        get
        {
            var lots = Buys.Where(b => b.Price > 0).ToList();
            if (lots.Count == 0) return false;
            var withQty = lots.Count(b => b.Quantity is > 0);
            return withQty > 0 && withQty < lots.Count;
        }
    }

    [JsonIgnore]
    public decimal? AvgBuy
    {
        get
        {
            var lots = Buys.Where(b => b.Price > 0).ToList();
            if (lots.Count == 0) return null;
            var withQty = lots.Where(b => b.Quantity is > 0).ToList();
            if (withQty.Count > 0)
            {
                var qty = withQty.Sum(b => b.Quantity!.Value);
                return qty <= 0 ? null : (withQty.Sum(b => b.Price * b.Quantity!.Value) + withQty.Sum(b => b.Fee ?? 0m) / 1000m) / qty;
            }
            return lots.Average(b => b.Price);
        }
    }

    /// <summary>Realized P&L (VND) using FIFO matching of sells against buy lots.</summary>
    [JsonIgnore]
    public decimal? TotalDividends =>
        Dividends.Count > 0 ? Dividends.Sum(d => d.TotalAmount) : null;

    [JsonIgnore]
    public decimal? RealizedPnl
    {
        get
        {
            if (Sells.Count == 0) return null;
            var lots = Buys.Where(b => b.Price > 0 && b.Quantity is > 0)
                          .OrderBy(b => b.BoughtAt)
                          .ThenBy(b => b.Id)
                          .Select(b => (Price: b.Price, Qty: b.Quantity!.Value, FeePerShare: (b.Fee ?? 0m) / b.Quantity!.Value))
                          .ToList();
            if (lots.Count == 0) return null;

            var lotIdx = 0;
            var lotRemaining = lots[0].Qty;
            decimal realized = 0m;

            foreach (var sell in Sells.Where(s => s.Quantity is > 0 && s.Price > 0)
                                       .OrderBy(s => s.SoldAt)
                                       .ThenBy(s => s.Id))
            {
                var toMatch = sell.Quantity!.Value;
                while (toMatch > 0 && lotIdx < lots.Count)
                {
                    var take = Math.Min(toMatch, lotRemaining);
                    realized += BrokerMoney.PositionValueVnd(sell.Price - lots[lotIdx].Price, take) - lots[lotIdx].FeePerShare * take;
                    lotRemaining -= take;
                    toMatch -= take;
                    if (lotRemaining <= 0)
                    {
                        lotIdx++;
                        if (lotIdx < lots.Count) lotRemaining = lots[lotIdx].Qty;
                    }
                }
                // Subtract trading fee + tax for this sell
                realized -= sell.Fee ?? 0m;
                realized -= sell.Tax ?? 0m;
            }

            return realized;
        }
    }

    /// <summary>Realized P&L (VND) broken down per sell order using FIFO matching.</summary>
    public Dictionary<string, decimal> ComputePerSellRealized()
    {
        var result = new Dictionary<string, decimal>(StringComparer.Ordinal);
        if (Sells.Count == 0) return result;
        var lots = Buys.Where(b => b.Price > 0 && b.Quantity is > 0)
                      .OrderBy(b => b.BoughtAt)
                      .ThenBy(b => b.Id)
                      .Select(b => (Price: b.Price, Qty: b.Quantity!.Value, FeePerShare: (b.Fee ?? 0m) / b.Quantity!.Value))
                      .ToList();
        if (lots.Count == 0) return result;

        var lotIdx = 0;
        var lotRemaining = lots[0].Qty;

        foreach (var sell in Sells.Where(s => s.Quantity is > 0 && s.Price > 0)
                                   .OrderBy(s => s.SoldAt)
                                   .ThenBy(s => s.Id))
        {
            var toMatch = sell.Quantity!.Value;
            decimal sellRealized = 0m;
            while (toMatch > 0 && lotIdx < lots.Count)
            {
                var take = Math.Min(toMatch, lotRemaining);
                sellRealized += BrokerMoney.PositionValueVnd(sell.Price - lots[lotIdx].Price, take) - lots[lotIdx].FeePerShare * take;
                lotRemaining -= take;
                toMatch -= take;
                if (lotRemaining <= 0)
                {
                    lotIdx++;
                    if (lotIdx < lots.Count) lotRemaining = lots[lotIdx].Qty;
                }
            }
            sellRealized -= sell.Fee ?? 0m;
            sellRealized -= sell.Tax ?? 0m;
            result[sell.Id] = sellRealized;
        }

        return result;
    }

    [JsonIgnore]
    public decimal? RealizedPnlPct
    {
        get
        {
            var pnl = RealizedPnl;
            if (pnl is null) return null;
            var sold = SoldQuantity;
            if (sold is null or 0) return null;
            var lots = Buys.Where(b => b.Price > 0 && b.Quantity is > 0)
                           .OrderBy(b => b.BoughtAt).ThenBy(b => b.Id)
                           .Select(b => (UnitCost: BrokerMoney.PositionValueVnd(b.Price, 1m) + (b.Fee ?? 0m) / b.Quantity!.Value,
                                         Qty: b.Quantity!.Value))
                           .ToList();
            var toMatch = sold.Value;
            decimal costSold = 0m;
            foreach (var lot in lots)
            {
                var matched = Math.Min(toMatch, lot.Qty);
                costSold += matched * lot.UnitCost;
                toMatch -= matched;
            }
            if (costSold == 0) return null;
            return pnl.Value / costSold * 100m;
        }
    }

    [JsonIgnore]
    public bool IsClosed => Sells.Count > 0 && (RemainingQuantity is null or 0);

    [JsonIgnore]
    public DateTime? ClosedAt =>
        IsClosed ? Sells.Where(s => s.SoldAt != default).MaxBy(s => s.SoldAt)?.SoldAt : null;

    public decimal? PnlPct(decimal? current)
    {
        var avg = AvgBuy;
        if (avg is null or 0 || current is null or 0) return null;
        return (current.Value - avg.Value) / avg.Value * 100m;
    }

    /// <summary>Unrealized P&L on remaining (unsold) shares.</summary>
    public decimal? PnlAmount(decimal? current)
    {
        var qty = RemainingQuantity;
        if (qty is null or 0) return null;
        var avg = AvgBuy;
        if (avg is null or 0 || current is null or 0) return null;
        return BrokerMoney.PositionValueVnd(current.Value, qty.Value) - BrokerMoney.PositionValueVnd(avg.Value, qty.Value);
    }

    public decimal? MarketValueVnd(decimal? current)
    {
        var qty = RemainingQuantity;
        if (qty is null or 0 || current is null or 0) return null;
        return BrokerMoney.PositionValueVnd(current.Value, qty.Value);
    }

    public BrokerNote? LatestNote =>
        Notes.OrderByDescending(n => n.At).FirstOrDefault();
}

public class BrokerLot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime BoughtAt { get; set; } = DateTime.Today;
    public decimal Price { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? StopLoss { get; set; }
    public BrokerLevelInputMode? StopLossMode { get; set; }
    public decimal? StopLossInput { get; set; }
    public decimal? TargetPrice { get; set; }
    public BrokerLevelInputMode? TargetPriceMode { get; set; }
    public decimal? TargetPriceInput { get; set; }
    public decimal? Fee { get; set; }
    public string? Note { get; set; }
    public List<string> Tags { get; set; } = [];
}

public class BrokerSell
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime SoldAt { get; set; } = DateTime.Today;
    public decimal Price { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? Fee { get; set; }
    public decimal? Tax { get; set; }
    public string? Note { get; set; }
}

public class BrokerNote
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime At { get; set; } = DateTime.Now;
    public BrokerNoteKind Kind { get; set; } = BrokerNoteKind.Broker;
    public string Text { get; set; } = "";
    public string? AiExplain { get; set; }
}

public class BrokerDividend
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime ExDate { get; set; } = DateTime.Today;
    public DateTime? PayDate { get; set; }
    public decimal AmountPerShare { get; set; }
    public int Quantity { get; set; }
    public decimal TotalAmount => AmountPerShare * Quantity;
    public string? Note { get; set; }
}

// ── Sync actions (FE → API CRUD) ──

public abstract record BrokerSyncAction(string Action);
public record PositionSyncAction(string Action, BrokerPosition Position) : BrokerSyncAction(Action);
public record LotSyncAction(string Action, BrokerLot Lot) : BrokerSyncAction(Action);
public record SellSyncAction(string Action, BrokerSell Sell) : BrokerSyncAction(Action);
public record NoteSyncAction(string Action, BrokerNote Note) : BrokerSyncAction(Action);
public record DividendSyncAction(string Action, BrokerDividend Dividend) : BrokerSyncAction(Action);

public sealed class BrokerCashFlowEntry
{
    public DateTime Date { get; init; }
    public string Symbol { get; init; } = "";
    public CashFlowKind Kind { get; init; }
    public decimal Amount { get; init; }
    public string? Note { get; init; }
}

public sealed class BrokerCashFlowReport
{
    public List<BrokerCashFlowEntry> Entries { get; init; } = [];
    public decimal TotalInvested { get; init; }
    public decimal TotalReceived { get; init; }
    public decimal TotalFees { get; init; }
    public decimal TotalTaxes { get; init; }
    public decimal TotalDividends { get; init; }
    public decimal NetCashFlow => TotalReceived + TotalDividends - TotalInvested - TotalFees - TotalTaxes;
    public bool HasData => Entries.Count > 0;
}

public static class BrokerCashFlowCalculator
{
    public static BrokerCashFlowReport Compute(BrokerPortfolio portfolio)
    {
        var entries = new List<BrokerCashFlowEntry>();
        var allPositions = (portfolio.Positions ?? []).Concat(portfolio.ClosedPositions ?? []);

        foreach (var p in allPositions)
        {
            foreach (var b in p.Buys.Where(b => b.Price > 0 && b.Quantity is > 0))
            {
                entries.Add(new BrokerCashFlowEntry
                {
                    Date = b.BoughtAt,
                    Symbol = p.Symbol,
                    Kind = CashFlowKind.Buy,
                    Amount = -BrokerMoney.PositionValueVnd(b.Price, b.Quantity!.Value),
                    Note = b.Note
                });

                if (b.Fee is > 0)
                    entries.Add(new BrokerCashFlowEntry
                    {
                        Date = b.BoughtAt,
                        Symbol = p.Symbol,
                        Kind = CashFlowKind.Fee,
                        Amount = -b.Fee.Value,
                        Note = "Trading_CashFlow_Fee"
                    });
            }

            foreach (var s in p.Sells.Where(s => s.Price > 0 && s.Quantity is > 0))
            {
                entries.Add(new BrokerCashFlowEntry
                {
                    Date = s.SoldAt,
                    Symbol = p.Symbol,
                    Kind = CashFlowKind.Sell,
                    Amount = BrokerMoney.PositionValueVnd(s.Price, s.Quantity!.Value),
                    Note = s.Note
                });

                if (s.Fee is > 0)
                    entries.Add(new BrokerCashFlowEntry
                    {
                        Date = s.SoldAt,
                        Symbol = p.Symbol,
                        Kind = CashFlowKind.Fee,
                        Amount = -s.Fee.Value,
                        Note = "Trading_CashFlow_Fee"
                    });

                if (s.Tax is > 0)
                    entries.Add(new BrokerCashFlowEntry
                    {
                        Date = s.SoldAt,
                        Symbol = p.Symbol,
                        Kind = CashFlowKind.Tax,
                        Amount = -s.Tax.Value,
                        Note = "Trading_CashFlow_Tax"
                    });
            }

            foreach (var d in p.Dividends ?? [])
            {
                var payDate = d.PayDate ?? d.ExDate;
                entries.Add(new BrokerCashFlowEntry
                {
                    Date = payDate,
                    Symbol = p.Symbol,
                    Kind = CashFlowKind.Dividend,
                    Amount = d.TotalAmount,
                    Note = d.Note
                });
            }
        }

        entries = entries.OrderByDescending(e => e.Date).ThenBy(e => e.Symbol).ToList();

        return new BrokerCashFlowReport
        {
            Entries = entries,
            TotalInvested = entries.Where(e => e.Kind == CashFlowKind.Buy).Sum(e => -e.Amount),
            TotalReceived = entries.Where(e => e.Kind == CashFlowKind.Sell).Sum(e => e.Amount),
            TotalFees = entries.Where(e => e.Kind == CashFlowKind.Fee).Sum(e => -e.Amount),
            TotalTaxes = entries.Where(e => e.Kind == CashFlowKind.Tax).Sum(e => -e.Amount),
            TotalDividends = entries.Where(e => e.Kind == CashFlowKind.Dividend).Sum(e => e.Amount)
        };
    }
}

public static class BrokerStatusLabels
{
    public static string Vi(BrokerPositionStatus status) => status switch
    {
        BrokerPositionStatus.ChuaQuyet => "Trading_BrokerStatus_ChuaQuyet",
        BrokerPositionStatus.ChoMua => "Trading_BrokerStatus_ChoMua",
        BrokerPositionStatus.NamGiu => "Trading_BrokerStatus_NamGiu",
        BrokerPositionStatus.CatLo => "Trading_BrokerStatus_CatLo",
        BrokerPositionStatus.ChotLoi => "Trading_BrokerStatus_ChotLoi",
        BrokerPositionStatus.BoTheoDoi => "Trading_BrokerStatus_BoTheoDoi",
        BrokerPositionStatus.DaDong => "Trading_BrokerStatus_DaDong",
        _ => status.ToString()
    };

    public static string Vi(BrokerNoteKind kind) => kind == BrokerNoteKind.Self ? "Trading_BrokerStatus_Self" : "Trading_BrokerStatus_Broker";
}

public static class BrokerMoney
{
    /// <summary>Giá CP VN trong app là nghìn đồng (VD: 28.12 = 28.120đ/CP).</summary>
    public const decimal PriceUnitVnd = 1000m;

    public static decimal PositionValueVnd(decimal priceInThousands, decimal quantity) =>
        priceInThousands * quantity * PriceUnitVnd;
}

public static class BrokerFormat
{
    public static string Quantity(decimal? qty) =>
        qty is null or 0 ? "—" : qty.Value.ToString("0.##");

    public static string VndPlain(decimal amountVnd) => FormatVnd(amountVnd);

    public static string Vnd(decimal? amountVnd)
    {
        if (amountVnd is null) return "—";
        return FormatVndSigned(amountVnd.Value);
    }

    public static string Pct(decimal? pct) =>
        pct is null ? "—" : $"{pct.Value:N2}%";

    private static string FormatVndSigned(decimal amountVnd)
    {
        var sign = amountVnd > 0 ? "+" : amountVnd < 0 ? "−" : "";
        return $"{sign}{FormatVnd(Math.Abs(amountVnd))}";
    }

    private static string FormatVnd(decimal amountVnd)
    {
        // ponytail: suffix follows the UI language; en uses short forms (B / M / k) for table width.
        if (amountVnd >= 1_000_000_000m)
            return Suffix(amountVnd / 1_000_000_000m, "N2", " tỷ đ", "B VND");
        if (amountVnd >= 1_000_000m)
            return Suffix(amountVnd / 1_000_000m, "N2", " triệu đ", "M VND");
        if (amountVnd >= 1_000m)
            return Suffix(amountVnd / 1_000m, "N1", " nghìn đ", "k VND");
        return Suffix(amountVnd, "N0", " đ", " VND");
    }

    private static bool IsVi => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi";

    private static string Suffix(decimal v, string format, string vi, string en) =>
        v.ToString(format) + (IsVi ? vi : en);
}

public sealed class BrokerPortfolioStats
{
    public int SymbolCount { get; init; }
    public int TrackedCount { get; init; }
    public int MissingQtyCount { get; init; }
    public decimal TotalCost { get; init; }
    public decimal TotalMarketValue { get; init; }
    public decimal TotalPnl { get; init; }
    public decimal? TotalPnlPct => TotalCost > 0 ? TotalPnl / TotalCost * 100m : null;
    public decimal TotalQuantity { get; init; }
    public int WinningCount { get; init; }
    public int LosingCount { get; init; }
    public int FlatCount { get; init; }
    public bool HasMoneyStats => TrackedCount > 0;

    public decimal TotalRealized { get; init; }
    public int ClosedCount { get; init; }
    public bool HasRealized => ClosedCount > 0;
}

public static class BrokerPortfolioStatsCalculator
{
    public static BrokerPortfolioStats Compute(
        BrokerPortfolio portfolio,
        IReadOnlyDictionary<string, decimal> quotes)
    {
        decimal totalCost = 0, totalMkt = 0, totalPnl = 0, totalQty = 0;
        var winning = 0;
        var losing = 0;
        var flat = 0;
        var tracked = 0;
        var missingQty = 0;
        var positions = portfolio.Positions ?? [];

        foreach (var p in positions)
        {
            if (p.IsClosed) continue;

            var cost = p.RemainingCostBasis;
            var qty = p.RemainingQuantity;
            if (qty is null or 0 || cost is null or 0)
            {
                missingQty++;
                continue;
            }

            if (!quotes.TryGetValue(p.Symbol, out var current) || current <= 0)
            {
                missingQty++;
                continue;
            }

            var pnl = p.PnlAmount(current) ?? 0m;
            var mkt = p.MarketValueVnd(current) ?? 0m;
            tracked++;
            totalCost += cost.Value;
            totalMkt += mkt;
            totalPnl += pnl;
            totalQty += qty.Value;

            if (pnl > 0) winning++;
            else if (pnl < 0) losing++;
            else flat++;
        }

        return new BrokerPortfolioStats
        {
            SymbolCount = positions.Count,
            TrackedCount = tracked,
            MissingQtyCount = missingQty,
            TotalCost = totalCost,
            TotalMarketValue = totalMkt,
            TotalPnl = totalPnl,
            TotalQuantity = totalQty,
            WinningCount = winning,
            LosingCount = losing,
            FlatCount = flat,
            TotalRealized = ComputeRealized(portfolio),
            ClosedCount = (portfolio.ClosedPositions?.Count ?? 0)
        };
    }

    public static decimal ComputeRealized(BrokerPortfolio portfolio)
    {
        var closed = portfolio.ClosedPositions ?? [];
        var openWithSells = (portfolio.Positions ?? []).Where(p => p.Sells.Count > 0);
        return closed.Sum(p => p.RealizedPnl ?? 0m)
             + openWithSells.Sum(p => p.RealizedPnl ?? 0m);
    }

    public static BrokerPerformanceReport ComputePerformance(BrokerPortfolio portfolio)
    {
        var closed = portfolio.ClosedPositions ?? [];
        var openWithSells = (portfolio.Positions ?? []).Where(p => p.Sells.Count > 0);

        var allPositions = closed.Concat(openWithSells).ToList();
        var perSellPnl = allPositions
            .SelectMany(p =>
            {
                var map = p.ComputePerSellRealized();
                return p.Sells
                    .Where(s => s.Quantity is > 0 && s.Price > 0)
                    .Select(s => (Position: p, Sell: s, Pnl: map.TryGetValue(s.Id, out var v) ? v : 0m));
            })
            .ToList();

        if (perSellPnl.Count == 0)
            return new BrokerPerformanceReport();

        var byMonth = perSellPnl
            .GroupBy(x => new { x.Sell.SoldAt.Year, x.Sell.SoldAt.Month })
            .OrderByDescending(g => g.Key.Year * 100 + g.Key.Month)
            .Select(g =>
            {
                var trades = g.Select(x => (Symbol: x.Position.Symbol, Pnl: x.Pnl)).ToList();
                var wins = trades.Where(t => t.Pnl > 0).ToList();
                var losses = trades.Where(t => t.Pnl < 0).ToList();
                return new BrokerPerformanceMonth
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Realized = trades.Sum(t => t.Pnl),
                    TradeCount = trades.Count,
                    WinCount = wins.Count,
                    LossCount = losses.Count,
                    AvgWin = wins.Count > 0 ? wins.Average(t => t.Pnl) : 0m,
                    AvgLoss = losses.Count > 0 ? losses.Average(t => t.Pnl) : 0m,
                    BestSymbol = trades.MaxBy(t => t.Pnl).Symbol,
                    WorstSymbol = trades.MinBy(t => t.Pnl).Symbol
                };
            })
            .ToList();

        var totalRealized = byMonth.Sum(m => m.Realized);
        var totalTrades = byMonth.Sum(m => m.TradeCount);
        var totalWins = byMonth.Sum(m => m.WinCount);
        var totalLosses = byMonth.Sum(m => m.LossCount);

        return new BrokerPerformanceReport
        {
            Months = byMonth,
            TotalRealized = totalRealized,
            TotalTrades = totalTrades,
            TotalWins = totalWins,
            TotalLosses = totalLosses,
            WinRate = totalTrades > 0 ? (decimal)totalWins / totalTrades * 100m : 0m
        };
    }
}

public sealed class BrokerPerformanceReport
{
    public List<BrokerPerformanceMonth> Months { get; init; } = [];
    public decimal TotalRealized { get; init; }
    public int TotalTrades { get; init; }
    public int TotalWins { get; init; }
    public int TotalLosses { get; init; }
    public decimal WinRate { get; init; }
    public bool HasData => TotalTrades > 0;
}

public sealed class BrokerPerformanceMonth
{
    public int Year { get; init; }
    public int Month { get; init; }
    public string Period => $"{Year}-{Month:D2}";
    public decimal Realized { get; init; }
    public int TradeCount { get; init; }
    public int WinCount { get; init; }
    public int LossCount { get; init; }
    public decimal AvgWin { get; init; }
    public decimal AvgLoss { get; init; }
    public string BestSymbol { get; init; } = "";
    public string WorstSymbol { get; init; } = "";
}

// ── PnL summary (winners/losers, profit factor, realized vs unrealized, sector) ──

public sealed class BrokerPnlEntry
{
    public string Symbol { get; init; } = "";
    public string Sector { get; init; } = "";
    public decimal? CurrentPrice { get; init; }
    public decimal? AvgBuy { get; init; }
    public decimal CostBasisVnd { get; init; }
    public decimal? PnlPct { get; init; }
    public decimal PnlAmount { get; init; }
    public decimal? RealizedPnl { get; init; }
    public bool IsClosed { get; init; }
}

public sealed class BrokerSectorPnl
{
    public string Sector { get; init; } = "";
    public int SymbolCount { get; init; }
    public decimal TotalPnl { get; init; }
    public decimal? PnlPct { get; init; }
}

public sealed class BrokerPnlSummary
{
    public decimal TotalWinAmount { get; init; }
    public decimal TotalLossAmount { get; init; }
    public decimal NetPnl => TotalWinAmount + TotalLossAmount;
    public decimal? ProfitFactor => TotalLossAmount != 0
        ? TotalWinAmount / Math.Abs(TotalLossAmount) : null;
    public int WinCount { get; init; }
    public int LossCount { get; init; }
    public int FlatCount { get; init; }
    public decimal WinRate => (WinCount + LossCount) > 0
        ? (decimal)WinCount / (WinCount + LossCount) * 100m : 0m;
    public decimal AvgWin => WinCount > 0 ? TotalWinAmount / WinCount : 0m;
    public decimal AvgLoss => LossCount > 0 ? TotalLossAmount / LossCount : 0m;
    public decimal? WinLossRatio => AvgLoss != 0 ? AvgWin / Math.Abs(AvgLoss) : null;

    public decimal Realized { get; init; }
    public decimal Unrealized { get; init; }
    public decimal TotalPnl => Realized + Unrealized;

    public List<BrokerPnlEntry> Winners { get; init; } = [];
    public List<BrokerPnlEntry> Losers { get; init; } = [];
    public List<BrokerPnlEntry> AllPositions { get; init; } = [];
    public List<BrokerSectorPnl> SectorBreakdown { get; init; } = [];
    public bool HasData => AllPositions.Count > 0;
}

public static class BrokerPnlSummaryCalculator
{
    public static BrokerPnlSummary Compute(
        BrokerPortfolio portfolio,
        IReadOnlyDictionary<string, decimal> quotes)
    {
        var entries = new List<BrokerPnlEntry>();
        decimal realizedTotal = 0m;
        decimal unrealizedTotal = 0m;

        // Open positions: unrealized PnL on remaining qty + partial realized from sells
        foreach (var p in portfolio.Positions ?? [])
        {
            var current = quotes.TryGetValue(p.Symbol, out var v) ? v : (decimal?)null;
            var pnlAmount = p.PnlAmount(current) ?? 0m;
            var realized = p.RealizedPnl ?? 0m;
            unrealizedTotal += pnlAmount;
            realizedTotal += realized;

            entries.Add(new BrokerPnlEntry
            {
                Symbol = p.Symbol,
                Sector = p.Sector ?? "",
                CurrentPrice = current,
                AvgBuy = p.AvgBuy,
                CostBasisVnd = p.CostBasis ?? 0m,
                PnlPct = p.PnlPct(current),
                PnlAmount = pnlAmount + realized,
                RealizedPnl = realized,
                IsClosed = p.IsClosed
            });
        }

        // Closed positions: realized only
        foreach (var p in portfolio.ClosedPositions ?? [])
        {
            var realized = p.RealizedPnl ?? 0m;
            realizedTotal += realized;
            entries.Add(new BrokerPnlEntry
            {
                Symbol = p.Symbol,
                Sector = p.Sector ?? "",
                CurrentPrice = null,
                AvgBuy = p.AvgBuy,
                CostBasisVnd = p.CostBasis ?? 0m,
                PnlPct = p.RealizedPnlPct,
                PnlAmount = realized,
                RealizedPnl = realized,
                IsClosed = true
            });
        }

        if (entries.Count == 0)
            return new BrokerPnlSummary();

        var winners = entries.Where(e => e.PnlAmount > 0)
            .OrderByDescending(e => e.PnlPct ?? decimal.MinValue)
            .ThenByDescending(e => e.PnlAmount)
            .ToList();
        var losers = entries.Where(e => e.PnlAmount < 0)
            .OrderBy(e => e.PnlPct ?? decimal.MaxValue)
            .ThenBy(e => e.PnlAmount)
            .ToList();
        var flat = entries.Count(e => e.PnlAmount == 0);

        var sectorBreakdown = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Sector))
            .GroupBy(e => e.Sector, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var totalPnl = g.Sum(e => e.PnlAmount);
                var totalCost = g.Sum(e => e.CostBasisVnd);
                return new BrokerSectorPnl
                {
                    Sector = g.Key,
                    SymbolCount = g.Count(),
                    TotalPnl = totalPnl,
                    PnlPct = totalCost > 0 ? totalPnl / totalCost * 100m : null
                };
            })
            .OrderByDescending(s => s.TotalPnl)
            .ToList();

        return new BrokerPnlSummary
        {
            TotalWinAmount = winners.Sum(e => e.PnlAmount),
            TotalLossAmount = losers.Sum(e => e.PnlAmount),
            WinCount = winners.Count,
            LossCount = losers.Count,
            FlatCount = flat,
            Realized = realizedTotal,
            Unrealized = unrealizedTotal,
            Winners = winners,
            Losers = losers,
            AllPositions = entries,
            SectorBreakdown = sectorBreakdown
        };
    }
}
