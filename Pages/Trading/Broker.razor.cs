using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BlazorWasmPortfolioGhAction.Components;
using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;
using BlazorWasmPortfolioGhAction.Pages.Trading.Components;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Localization;
using BlazorWasmPortfolioGhAction.Services.Trading;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.Trading;

public partial class Broker
{
    [Inject] private IBrokerDeskStore Store { get; set; } = default!;
    [Inject] private IVnMarketClient Market { get; set; } = default!;
    [Inject] private VnSectorService Sectors { get; set; } = default!;
    [Inject] private MoneyFlowScanService MoneyFlowScan { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    private BrokerPortfolio _portfolio = new();
    private Dictionary<string, decimal> _quotes = new(StringComparer.OrdinalIgnoreCase);
    private string? _selected;
    private string? _selectedId;
    private bool _selectedIsClosed;
    private BrokerQuickSellModal? _quickSellModal;
    private BrokerPosition? _quickSellPosition;
    private bool _loading = true;
    private bool _busy;
    private bool _priceBusy;
    private bool _dirty;
    private bool _messageError;
    private string? _message;
    private int _importInputKey;
    private DateTime? _priceUpdatedAt;
    private int _priceProgressDone;
    private int _priceProgressTotal;
    private Timer? _persistTimer;
    private Timer? _flashTimer;
    private bool _activeSlTpFlash;
    private CancellationTokenSource? _priceCts;

    // Undo last sell (5s window)
    private BrokerPosition? _undoSellPos;
    private BrokerSell? _undoSellEntry;
    private Timer? _undoTimer;

    private string _newSymbol = "";
    private decimal? _newPrice;
    private decimal? _newQty;
    private BrokerLevelInputMode _stopMode = BrokerLevelInputMode.Price;
    private BrokerLevelInputMode _targetMode = BrokerLevelInputMode.Price;
    private decimal? _stopInput;
    private decimal? _targetInput;
    private string _newNote = "";
    private readonly Dictionary<string, string> _fieldErrors = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, MoneyFlowSnapshot> _moneyFlowBySymbol = new(StringComparer.OrdinalIgnoreCase);
    private bool _moneyFlowScanned;
    private bool _moneyFlowBusy;
    private bool _toolsOpen;
    private bool _formOpen;
    private bool _wyckoffTab;

    private IReadOnlyList<string> WyckoffSymbols => _portfolio.Positions
        .Where(p => p.RemainingQuantity > 0)
        .Select(p => p.Symbol.Trim().ToUpperInvariant())
        .Where(s => s.Length >= 2).Distinct().ToList();

    private async Task SelectSymbolFromWyckoff(string symbol)
    {
        _wyckoffTab = false;
        await SelectSymbol(symbol);
    }

    private BrokerPosition? Selected
    {
        get
        {
            if (string.IsNullOrEmpty(_selected) && string.IsNullOrEmpty(_selectedId))
                return null;

            if (_selectedIsClosed)
            {
                return (!string.IsNullOrEmpty(_selectedId)
                        ? _portfolio.ClosedPositions?.FirstOrDefault(p => p.Id == _selectedId)
                        : null)
                    ?? _portfolio.ClosedPositions?.FirstOrDefault(p => p.Symbol.Equals(_selected, StringComparison.OrdinalIgnoreCase));
            }

            return (!string.IsNullOrEmpty(_selectedId)
                    ? _portfolio.Positions.FirstOrDefault(p => p.Id == _selectedId)
                    : null)
                ?? _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(_selected, StringComparison.OrdinalIgnoreCase))
                ?? _portfolio.ClosedPositions?.FirstOrDefault(p => p.Symbol.Equals(_selected, StringComparison.OrdinalIgnoreCase));
        }
    }

    private bool SelectedIsClosed =>
        Selected is not null && (_portfolio.ClosedPositions?.Contains(Selected) == true);

    private static string PosKey(BrokerPosition pos) => pos.Id ?? pos.Symbol;

    private decimal? Quote(string symbol) =>
        _quotes.TryGetValue(symbol, out var v) ? v : null;

    protected override async Task OnInitializedAsync()
    {
        _portfolio = await Store.LoadAsync();
        foreach (var p in _portfolio.Positions.Where(x => string.IsNullOrWhiteSpace(x.Sector)))
            p.Sector = await Sectors.FindSectorAsync(p.Symbol);
        _loading = false;
        if (_portfolio.Positions.Count == 0 && (_portfolio.ClosedPositions?.Count ?? 0) == 0)
            _formOpen = true;
        if (_portfolio.Positions.Count > 0)
            await RefreshPrices();
    }

    private async Task SelectSymbol(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        _selected = symbol;
        _selectedId = pos?.Id;
        _selectedIsClosed = pos is null;
        await JS.InvokeVoidAsync("eval", "document.getElementById('broker-detail-panel')?.scrollIntoView({behavior:'smooth',block:'start'})");
    }

    private async Task SelectClosed(BrokerPosition pos)
    {
        _selected = pos.Symbol;
        _selectedId = pos.Id;
        _selectedIsClosed = true;
        await JS.InvokeVoidAsync("eval", "document.getElementById('broker-detail-panel')?.scrollIntoView({behavior:'smooth',block:'start'})");
    }

    private async Task OnPositionClosed()
    {
        if (Selected is null) return;
        var pos = Selected;
        pos.Status = BrokerPositionStatus.DaDong;
        _portfolio.Positions.Remove(pos);
        _portfolio.ClosedPositions ??= [];
        _portfolio.ClosedPositions.Add(pos);
        _selected = null;
        _selectedId = null;
        _selectedIsClosed = false;
        await SyncArchivePosition(pos, isArchived: true, BrokerPositionStatus.DaDong);
        var realized = pos.RealizedPnl ?? 0m;
        Flash(L["Trading_BrokerFlash_Closed", pos.Symbol, BrokerFormat.Vnd(realized)]);
        await Task.CompletedTask;
    }

    private async Task OnPositionReopened()
    {
        if (Selected is null) return;
        var pos = Selected;
        if (_portfolio.ClosedPositions?.Contains(pos) != true) return;
        pos.Status = BrokerPositionStatus.NamGiu;
        _portfolio.ClosedPositions.Remove(pos);
        _portfolio.Positions.Add(pos);
        _selectedIsClosed = false;
        await SyncArchivePosition(pos, isArchived: false, BrokerPositionStatus.NamGiu);
        Flash(L["Trading_BrokerFlash_Reopened", pos.Symbol]);
        await Task.CompletedTask;
    }

    private async Task DeleteClosedSelected()
    {
        if (Selected is null) return;
        if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerFlash_DeleteClosed", Selected.Symbol].Value))
            return;
        var pos = Selected;
        var key = PosKey(pos);
        _portfolio.ClosedPositions?.Remove(pos);
        _selected = null;
        _selectedId = null;
        _selectedIsClosed = false;
        MarkDirty();
        var (ok, error) = await Store.DeletePositionAsync(key);
        if (ok) _dirty = false;
        else Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
    }

    private void PlaceFromRecommendation(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        GoTcbsTicket(symbol, "NB", pos?.EntryLow ?? pos?.AvgBuy, 100, null);
    }

    private void PlaceFromQuickSell(BrokerPosition pos)
    {
        GoTcbsTicket(pos.Symbol, "NS", Quote(pos.Symbol) ?? pos.AvgBuy, pos.RemainingQuantity, null);
    }

    private void GoTcbsTicket(string symbol, string side, decimal? price, decimal? qty, string? amend)
    {
        var query = new List<string>
        {
            "section=ticket",
            "side=" + Uri.EscapeDataString(side),
            "symbol=" + Uri.EscapeDataString(symbol)
        };
        if (price is > 0) query.Add("price=" + price.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (qty is > 0) query.Add("qty=" + qty.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(amend)) query.Add("amend=" + Uri.EscapeDataString(amend));
        Navigation.NavigateTo(CulturePath.AppRouteWithQuery(CultureService.UrlLang, "trading/tcbs", string.Join("&", query)));
    }

    private async Task OpenQuickSell(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        if (pos is null || pos.IsClosed || pos.RemainingQuantity is null or 0) return;
        _quickSellPosition = pos;
        await _quickSellModal!.Open(pos, Quote(symbol));
    }

    private async Task SubmitQuickSell(BrokerSell sell)
    {
        if (_quickSellPosition is null) return;
        var pos = _quickSellPosition;
        pos.Sells.Add(sell);
        MarkDirty();

        var (ok, error) = await Store.AddSellAsync(PosKey(pos), sell);
        if (ok) _dirty = false;
        else
        {
            Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
            _quickSellPosition = null;
            return;
        }

        if (pos.RemainingQuantity is null or 0)
        {
            await OnPositionClosedCore(pos);
        }
        else
        {
            var realized = pos.RealizedPnl ?? 0m;
            SetupUndoSell(pos, sell);
            Flash(L["Trading_BrokerFlash_Sold", pos.Symbol, sell.Price.ToString("N2"), sell.Quantity ?? 0, BrokerFormat.Vnd(realized)]);
        }
        _quickSellPosition = null;
        await Task.CompletedTask;
    }

    private void SetupUndoSell(BrokerPosition pos, BrokerSell sell)
    {
        _undoSellPos = pos;
        _undoSellEntry = sell;
        _undoTimer?.Dispose();
        _undoTimer = new Timer(_ =>
        {
            try
            {
                _ = InvokeAsync(() =>
                {
                    _undoSellPos = null;
                    _undoSellEntry = null;
                    StateHasChanged();
                    return Task.CompletedTask;
                });
            }
            catch { /* disposed */ }
        }, null, 5000, Timeout.Infinite);
    }

    private async Task UndoLastSell()
    {
        if (_undoSellEntry is null || _undoSellPos is null) return;
        var pos = _undoSellPos;
        var sell = _undoSellEntry;
        _undoTimer?.Dispose();
        _undoSellPos = null;
        _undoSellEntry = null;

        var wasClosed = pos.IsClosed;
        pos.Sells.Remove(sell);
        MarkDirty();

        var (ok, error) = await Store.DeleteSellAsync(PosKey(pos), sell.Id);
        if (ok)
        {
            _dirty = false;
            if (wasClosed && !_portfolio.Positions.Contains(pos))
            {
                _portfolio.ClosedPositions?.Remove(pos);
                pos.Status = BrokerPositionStatus.NamGiu;
                _portfolio.Positions.Add(pos);
                await SyncArchivePosition(pos, isArchived: false, BrokerPositionStatus.NamGiu);
            }
            Flash(L["Trading_BrokerFlash_UndoSold", pos.Symbol, sell.Quantity ?? 0]);
        }
        else
        {
            Flash(L["Trading_BrokerFlash_UndoFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
        }
    }

    private async Task OnPositionClosedCore(BrokerPosition pos)
    {
        pos.Status = BrokerPositionStatus.DaDong;
        _portfolio.Positions.Remove(pos);
        _portfolio.ClosedPositions ??= [];
        _portfolio.ClosedPositions.Add(pos);
        if (_selected?.Equals(pos.Symbol, StringComparison.OrdinalIgnoreCase) == true && !_selectedIsClosed)
        {
            _selected = null;
            _selectedId = null;
        }
        await SyncArchivePosition(pos, isArchived: true, BrokerPositionStatus.DaDong);
        var realized = pos.RealizedPnl ?? 0m;
        Flash(L["Trading_BrokerFlash_Closed", pos.Symbol, BrokerFormat.Vnd(realized)]);
        await Task.CompletedTask;
    }

    private void MarkDirty()
    {
        _dirty = true;
        _portfolio.UpdatedAt = DateTime.Now;
        SchedulePersistDraft();
    }

    private void SchedulePersistDraft()
    {
        _persistTimer?.Dispose();
        _persistTimer = new Timer(_ =>
        {
            try
            {
                _ = InvokeAsync(PersistDraftAsync);
            }
            catch
            {
                // Component may be disposed.
            }
        }, null, 500, Timeout.Infinite);
    }

    private async Task PersistDraftAsync()
    {
        try
        {
            await Store.SaveDraftAsync(_portfolio);
        }
        catch
        {
            // Ignore localStorage failures (private mode, quota, etc.).
        }
    }

    // ── Direct CRUD sync (no debounce, no full-portfolio PUT) ──

    private async Task SyncPositionUpdate(BrokerPosition pos)
    {
        MarkDirty();
        var (ok, error) = await Store.UpdatePositionAsync(PosKey(pos), pos);
        if (ok) _dirty = false;
        else
        {
            Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
        }
    }

    private async Task SyncArchivePosition(BrokerPosition pos, bool isArchived, BrokerPositionStatus status)
    {
        MarkDirty();
        var (ok, error) = await Store.ArchivePositionAsync(PosKey(pos), isArchived, status);
        if (ok) _dirty = false;
        else
        {
            Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
        }
    }

    private Task OnEditorSyncVoid(BrokerSyncAction action) => OnEditorSync(action);

    private async Task<bool> OnEditorSync(BrokerSyncAction action)
    {
        if (Selected is null) return false;
        var pos = Selected;
        var key = PosKey(pos);
        MarkDirty();

        try
        {
            var (ok, error) = action switch
            {
                PositionSyncAction posAction => posAction.Action switch
                {
                    "create" => await Store.CreatePositionAsync(posAction.Position),
                    "update" => await Store.UpdatePositionAsync(key, posAction.Position),
                    _ => (false, $"Unknown position action: {posAction.Action}")
                },
                LotSyncAction lotAction => lotAction.Action switch
                {
                    "create" => await Store.AddLotAsync(key, lotAction.Lot),
                    "update" => await Store.UpdateLotAsync(key, lotAction.Lot),
                    "delete" => await Store.DeleteLotAsync(key, lotAction.Lot.Id),
                    _ => (false, $"Unknown lot action: {lotAction.Action}")
                },
                SellSyncAction sellAction => sellAction.Action switch
                {
                    "create" => await Store.AddSellAsync(key, sellAction.Sell),
                    "update" => await Store.UpdateSellAsync(key, sellAction.Sell),
                    "delete" => await Store.DeleteSellAsync(key, sellAction.Sell.Id),
                    _ => (false, $"Unknown sell action: {sellAction.Action}")
                },
                NoteSyncAction noteAction => noteAction.Action switch
                {
                    "create" => await Store.AddNoteAsync(key, noteAction.Note),
                    "update" => await Store.UpdateNoteAsync(key, noteAction.Note),
                    "delete" => await Store.DeleteNoteAsync(key, noteAction.Note.Id),
                    _ => (false, $"Unknown note action: {noteAction.Action}")
                },
                DividendSyncAction divAction => divAction.Action switch
                {
                    "create" => await Store.AddDividendAsync(key, divAction.Dividend),
                    "update" => await Store.UpdateDividendAsync(key, divAction.Dividend),
                    "delete" => await Store.DeleteDividendAsync(key, divAction.Dividend.Id),
                    _ => (false, $"Unknown dividend action: {divAction.Action}")
                },
                _ => (false, $"Unknown sync action: {action.GetType().Name}")
            };

            if (ok)
            {
                _dirty = false;
                if (action is PositionSyncAction && pos.Status == BrokerPositionStatus.DaDong && _portfolio.Positions.Remove(pos))
                {
                    _portfolio.ClosedPositions ??= [];
                    _portfolio.ClosedPositions.Add(pos);
                    _selected = null;
                    _selectedId = null;
                    _selectedIsClosed = false;
                }
                RefreshPriceAlerts();
                return true;
            }

            Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
            return false;
        }
        catch (Exception ex)
        {
            Flash(L["Trading_BrokerFlash_SyncException", ex.GetType().Name, ex.Message], error: true);
            await ReloadPortfolioSilent();
            return false;
        }
    }

    private void RefreshPriceAlerts()
    {
        CheckAlerts();
        StateHasChanged();
    }

    private async Task FlushPendingSavesAsync()
    {
        try
        {
            await Store.SaveDraftAsync(_portfolio);
        }
        catch
        {
            // Best-effort flush on navigation away.
        }
    }

    private void OnSymbolInput()
    {
        _newSymbol = _newSymbol.Trim().ToUpperInvariant();
        ClearFieldError("symbol");
    }

    private void ClearFieldError(string field)
    {
        if (_fieldErrors.Remove(field) && _fieldErrors.Count == 0 && _messageError)
            _message = null;
    }

    private void SetFieldError(string field, string message) => _fieldErrors[field] = L[message].Value;

    private string FieldClass(string field) =>
        _fieldErrors.ContainsKey(field) ? "ts-input-invalid" : "";

    private bool ValidateForm(out string symbol)
    {
        _fieldErrors.Clear();
        symbol = "";

        if (!BrokerInputValidation.TryNormalizeSymbol(_newSymbol, out symbol, out var symErr))
            SetFieldError("symbol", symErr!);
        if (!BrokerInputValidation.TryValidateBuyPrice(_newPrice, out var priceErr))
            SetFieldError("price", priceErr!);
        if (!BrokerInputValidation.TryValidateQuantity(_newQty, out var qtyErr))
            SetFieldError("qty", qtyErr!);
        if (!BrokerInputValidation.TryValidateNote(_newNote, out var noteErr))
            SetFieldError("note", noteErr!);

        if (_newPrice is > 0)
        {
            if (!BrokerLevelHelper.TryValidateStop(_newPrice.Value, _stopMode, _stopInput, out _, out var stopErr))
                SetFieldError("stop", stopErr!);
            if (!BrokerLevelHelper.TryValidateTarget(_newPrice.Value, _targetMode, _targetInput, out _, out var targetErr))
                SetFieldError("target", targetErr!);
        }

        return _fieldErrors.Count == 0;
    }

    private async Task PrefillBuyForm(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        if (pos is null) return;

        _formOpen = true;
        _newSymbol = pos.Symbol;
        if (pos.EntryLow is > 0)
            _newPrice = pos.EntryLow;
        if (pos.StopLoss is > 0)
        {
            _stopMode = BrokerLevelInputMode.Price;
            _stopInput = pos.StopLoss;
        }
        if (pos.TargetPrice is > 0)
        {
            _targetMode = BrokerLevelInputMode.Price;
            _targetInput = pos.TargetPrice;
        }
        if (!string.IsNullOrWhiteSpace(pos.RecommendationText))
            _newNote = pos.RecommendationText;
        await JS.InvokeVoidAsync("eval", "document.getElementById('broker-symbol')?.focus()");
    }

    private async Task DropRecommendation(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        if (pos is null) return;
        pos.Status = BrokerPositionStatus.BoTheoDoi;
        await SyncPositionUpdate(pos);
    }

    private async Task ReactivateRecommendation(string symbol)
    {
        var pos = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
        if (pos is null) return;
        pos.Status = pos.Buys.Count > 0 ? BrokerPositionStatus.NamGiu : BrokerPositionStatus.ChoMua;
        await SyncPositionUpdate(pos);
    }

    private async Task AddRecommendation()
    {
        if (!ValidateForm(out var symbol))
        {
            Flash(L["Trading_BrokerCheckFields"], error: true);
            return;
        }

        decimal? resolvedStop = null;
        decimal? resolvedTarget = null;
        if (_newPrice is > 0)
        {
            BrokerLevelHelper.TryValidateStop(_newPrice.Value, _stopMode, _stopInput, out resolvedStop, out _);
            BrokerLevelHelper.TryValidateTarget(_newPrice.Value, _targetMode, _targetInput, out resolvedTarget, out _);
        }

        _busy = true;
        try
        {
            var isNew = false;
            var existing = _portfolio.Positions.FirstOrDefault(p => p.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                isNew = true;
                existing = new BrokerPosition
                {
                    Symbol = symbol,
                    Sector = await Sectors.FindSectorAsync(symbol)
                };
                _portfolio.Positions.Add(existing);
            }

            // Chuyển từ ChờMua → NắmGiữ khi có lần mua đầu tiên
            if (existing.Status == BrokerPositionStatus.ChoMua)
                existing.Status = BrokerPositionStatus.NamGiu;

            var lot = new BrokerLot
            {
                BoughtAt = DateTime.Today,
                Price = _newPrice!.Value,
                Quantity = _newQty is > 0 ? _newQty : null,
                StopLossMode = _stopInput is > 0 ? _stopMode : null,
                StopLossInput = _stopInput is > 0 ? _stopInput : null,
                StopLoss = resolvedStop,
                TargetPriceMode = _targetInput is > 0 ? _targetMode : null,
                TargetPriceInput = _targetInput is > 0 ? _targetInput : null,
                TargetPrice = resolvedTarget,
                Note = string.IsNullOrWhiteSpace(_newNote) ? null : _newNote.Trim()
            };
            existing.Buys.Add(lot);

            var refPrice = existing.AvgBuy ?? _newPrice.Value;
            if (resolvedStop is > 0)
            {
                existing.StopLossMode = _stopMode;
                existing.StopLossInput = _stopInput;
                existing.StopLoss = BrokerLevelHelper.ResolveStop(refPrice, _stopMode, _stopInput) ?? resolvedStop;
            }
            if (resolvedTarget is > 0)
            {
                existing.TargetPriceMode = _targetMode;
                existing.TargetPriceInput = _targetInput;
                existing.TargetPrice = BrokerLevelHelper.ResolveTarget(refPrice, _targetMode, _targetInput) ?? resolvedTarget;
            }

            BrokerNote? newNote = null;
            if (!string.IsNullOrWhiteSpace(_newNote))
            {
                newNote = new BrokerNote
                {
                    At = DateTime.Now,
                    Kind = BrokerNoteKind.Broker,
                    Text = $"Mua @ {_newPrice.Value:N2}: {_newNote.Trim()}"
                };
                existing.Notes.Add(newNote);
            }

            _selected = existing.Symbol;
            _selectedId = existing.Id;
            _selectedIsClosed = false;
            var lotNo = existing.Buys.Count;
            _newSymbol = "";
            _newPrice = _newQty = _stopInput = _targetInput = null;
            _stopMode = _targetMode = BrokerLevelInputMode.Price;
            _newNote = "";
            _fieldErrors.Clear();
            MarkDirty();

            // Sync to API — create position (with nested lot+note) OR add lot to existing
            if (isNew)
            {
                var (ok, error) = await Store.CreatePositionAsync(existing);
                if (ok)
                {
                    _dirty = false;
                    _selectedId = existing.Id;
                }
                else Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            }
            else
            {
                var key = PosKey(existing);
                var allOk = true;
                var (ok, error) = await Store.AddLotAsync(key, lot);
                if (!ok) { allOk = false; Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true); }
                if (newNote is not null)
                {
                    var (okN, errN) = await Store.AddNoteAsync(key, newNote);
                    if (!okN) { allOk = false; Flash(L["Trading_BrokerFlash_SyncNote", errN ?? ""], error: true); }
                }
                // Update position-level stop/target/sector/status
                var (okP, errP) = await Store.UpdatePositionAsync(key, existing);
                if (!okP) { allOk = false; Flash(L["Trading_BrokerFlash_SyncPosition", errP ?? ""], error: true); }
                if (allOk) _dirty = false;
            }

            var avg = existing.AvgBuy;
            Flash(lotNo > 1
                ? L["Trading_BrokerAddedLot", lotNo, existing.Symbol, lot.Price, avg ?? lot.Price]
                : L["Trading_BrokerAddedSymbol", existing.Symbol, lot.Price]);

            await RefreshPrices(isNew ? [symbol] : null);
            await SelectSymbol(existing.Symbol);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task DeleteSelected()
    {
        if (Selected is null) return;
        if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerConfirmDeleteSymbol", Selected.Symbol].Value))
            return;

        var pos = Selected;
        var key = PosKey(pos);
        _portfolio.Positions.Remove(pos);
        _selected = null;
        _selectedId = null;
        _selectedIsClosed = false;
        MarkDirty();
        var (ok, error) = await Store.DeletePositionAsync(key);
        if (ok) _dirty = false;
        else
        {
            Flash(L["Trading_BrokerFlash_SyncFail", error ?? ""], error: true);
            await ReloadPortfolioSilent();
        }
    }

    private async Task ExportJson()
    {
        await Store.DownloadJsonAsync(_portfolio);
        Flash(L["Trading_BrokerSavedJson"]);
    }

    private async Task ExportCsv() => await Store.DownloadCsvAsync(_portfolio);

    private async Task ReloadPortfolioSilent()
    {
        var fromApi = await Store.LoadFromApiAsync();
        if (fromApi is null) return;
        _portfolio = fromApi;
        foreach (var p in _portfolio.Positions.Where(x => string.IsNullOrWhiteSpace(x.Sector)))
            p.Sector = await Sectors.FindSectorAsync(p.Symbol);
        _dirty = false;
        _selected = null;
        _selectedId = null;
        _selectedIsClosed = false;
        if (_portfolio.Positions.Count > 0)
            await RefreshPrices();
        else
            await InvokeAsync(StateHasChanged);
    }

    private async Task ReloadFromServer()
    {
        try
        {
            if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerConfirmReload"].Value))
                return;

            _persistTimer?.Dispose();
            _persistTimer = null;
            _priceCts?.Cancel();

            _selected = null;
            await InvokeAsync(StateHasChanged);

            var fromApi = await Store.LoadFromApiAsync();
            if (fromApi is null)
            {
                Flash(Store.LastLoadError ?? L["Trading_BrokerReloadFailed"], error: true);
                return;
            }

            _portfolio = fromApi;

            foreach (var p in _portfolio.Positions.Where(x => string.IsNullOrWhiteSpace(x.Sector)))
                p.Sector = await Sectors.FindSectorAsync(p.Symbol);

            _dirty = false;
            _quotes.Clear();
            var count = _portfolio.Positions.Count + (_portfolio.ClosedPositions?.Count ?? 0);
            Flash(L["Trading_BrokerReloadedFile", count]);

            if (_portfolio.Positions.Count > 0)
                await RefreshPrices();
        }
        catch (Exception ex)
        {
            Flash(L["Trading_BrokerImportError", ex.Message], error: true);
        }
    }

    private async Task ImportJson(InputFileChangeEventArgs e)
    {
        var file = e.File;
        try
        {
            if (file is null)
            {
                Flash(L["Trading_BrokerImportNoFile"], error: true);
                return;
            }

            await using var stream = file.OpenReadStream(maxAllowedSize: 2_000_000);
            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(json))
            {
                Flash(L["Trading_BrokerImportEmpty"], error: true);
                return;
            }

            var imported = Store.ParseJson(json);
            if (imported.Positions.Count == 0 && (imported.ClosedPositions?.Count ?? 0) == 0)
            {
                Flash(L["Trading_BrokerImportNoPositions"], error: true);
                return;
            }
            if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerConfirmImport"].Value))
                return;

            var current = await Store.LoadFromApiAsync();
            if (current is null)
            {
                Flash(L["Trading_BrokerImportBackupFail"], error: true);
                return;
            }
            await Store.DownloadJsonAsync(current);

            foreach (var p in imported.Positions.Where(x => string.IsNullOrWhiteSpace(x.Sector)))
                p.Sector = await Sectors.FindSectorAsync(p.Symbol);

            _portfolio = imported;
            _selected = null;
            await Store.SaveDraftAsync(_portfolio);

            var (synced, syncError) = await Store.ImportAsync(_portfolio);
            _dirty = !synced;

            Flash(synced
                ? $"Đã import {(_portfolio.Positions.Count + (_portfolio.ClosedPositions?.Count ?? 0))} mã và đồng bộ lên server."
                : L["Trading_BrokerImportOk", _portfolio.Positions.Count].Value + $" — sync fail: {syncError}",
                error: !synced);

            await RefreshPrices();
        }
        catch (Exception ex)
        {
            Flash(L["Trading_BrokerImportError", ex.Message], error: true);
        }
        finally
        {
            _importInputKey++;
        }
    }

    private async Task ScanPortfolioMoneyFlow()
    {
        var symbols = _portfolio.Positions?
            .Select(p => p.Symbol)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        if (symbols.Count == 0)
        {
            Flash(L["Trading_BrokerFlash_NoSymbols"], error: false);
            return;
        }

        _moneyFlowBusy = true;
        StateHasChanged();
        try
        {
            var results = await MoneyFlowScan.ScanManyAsync(symbols);
            _moneyFlowBySymbol = results.ToDictionary(r => r.Symbol, r => r, StringComparer.OrdinalIgnoreCase);
            _moneyFlowScanned = true;
            var waveCount = results.Count(r => r.MediumWaveSignal);
            Flash(waveCount > 0
                ? $"Đo xong {results.Count} mã — {waveCount} mã có sóng trung hạn."
                : $"Đo xong {results.Count} mã — chưa có sóng trung hạn.", error: false);
        }
        catch (Exception ex)
        {
            Flash(ex.Message, error: true);
        }
        finally
        {
            _moneyFlowBusy = false;
        }
    }

    private Task RefreshAllPrices() => RefreshPrices();

    private async Task RefreshPrices(IReadOnlyList<string>? symbolsOnly = null)
    {
        var symbols = (symbolsOnly ?? _portfolio.Positions.Select(p => p.Symbol).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (symbols.Count == 0) return;

        _priceCts?.Cancel();
        _priceCts = new CancellationTokenSource();
        var ct = _priceCts.Token;

        _priceBusy = true;
        _priceProgressDone = 0;
        _priceProgressTotal = symbols.Count;
        try
        {
            var progress = new Progress<int>(done =>
            {
                _priceProgressDone = done;
                try
                {
                    _ = InvokeAsync(StateHasChanged);
                }
                catch
                {
                    // Component may be disposed.
                }
            });
            var rows = await Market.GetLatestManyAsync(symbols, progress, ct: ct, forceRefresh: true);
            var updated = new Dictionary<string, decimal>(_quotes, StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows.GroupBy(s => s.Symbol, StringComparer.OrdinalIgnoreCase))
                updated[row.Key] = row.First().Close;
            _quotes = updated;
            _priceUpdatedAt = DateTime.Now;
        }
        catch (OperationCanceledException)
        {
            // User navigated away or started a new refresh.
        }
        catch (Exception ex)
        {
            Flash(L["Trading_BrokerPriceError", ex.Message], error: true);
        }
        finally
        {
            _priceBusy = false;
            _priceProgressDone = 0;
            _priceProgressTotal = 0;
            CheckAlerts();
            await InvokeAsync(StateHasChanged);
        }
    }

    private void CheckAlerts()
    {
        var alerts = new List<string>();
        var anyStop = false;
        foreach (var p in _portfolio.Positions)
        {
            if (p.IsClosed) continue;
            if (!_quotes.TryGetValue(p.Symbol, out var current) || current <= 0) continue;

            if (p.StopLoss is > 0 && current <= p.StopLoss.Value)
            {
                anyStop = true;
                alerts.Add(L["Trading_BrokerFlash_HitStop", p.Symbol, current.ToString("N2"), p.StopLoss.Value.ToString("N2")]);
            }
            if (p.TargetPrice is > 0 && current >= p.TargetPrice.Value)
                alerts.Add(L["Trading_BrokerFlash_HitTarget", p.Symbol, current.ToString("N2"), p.TargetPrice.Value.ToString("N2")]);
        }

        if (alerts.Count > 0)
        {
            _activeSlTpFlash = true;
            Flash(string.Join(" · ", alerts), error: anyStop);
        }
        else if (_activeSlTpFlash)
        {
            _activeSlTpFlash = false;
            DismissMessage();
        }
    }

    private void Flash(string text, bool error = false)
    {
        _flashTimer?.Dispose();
        _message = text;
        _messageError = error;
        if (!error)
        {
            _flashTimer = new Timer(_ =>
            {
                try
                {
                    _ = InvokeAsync(() =>
                    {
                        _message = null;
                        StateHasChanged();
                        return Task.CompletedTask;
                    });
                }
                catch
                {
                    // Component may be disposed.
                }
            }, null, 5000, Timeout.Infinite);
        }
    }

    private void DismissMessage()
    {
        _flashTimer?.Dispose();
        _undoTimer?.Dispose();
        _undoSellPos = null;
        _undoSellEntry = null;
        _message = null;
        _messageError = false;
        _activeSlTpFlash = false;
    }

    public override void Dispose()
    {
        _persistTimer?.Dispose();
        _flashTimer?.Dispose();
        _undoTimer?.Dispose();
        _priceCts?.Cancel();
        _priceCts?.Dispose();

        if (_dirty)
        {
            try
            {
                _ = FlushPendingSavesAsync();
            }
            catch
            {
                // Component may be disposed.
            }
        }

        base.Dispose();
    }
}
