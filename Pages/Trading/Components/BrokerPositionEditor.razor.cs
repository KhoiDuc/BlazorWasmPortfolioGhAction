using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.Trading.Components;

public partial class BrokerPositionEditor
{
    [Inject] private IBrokerGeminiClient Gemini { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter, EditorRequired] public BrokerPosition Position { get; set; } = new();
    [Parameter] public decimal? CurrentPrice { get; set; }
    [Parameter] public EventCallback<BrokerSyncAction> OnSync { get; set; }
    [Parameter] public Func<BrokerSyncAction, Task<bool>>? OnSyncAsync { get; set; }
    [Parameter] public EventCallback OnLevelsChanged { get; set; }
    [Parameter] public EventCallback OnDeleted { get; set; }
    [Parameter] public EventCallback OnClosed { get; set; }
    [Parameter] public EventCallback OnReopen { get; set; }
    [Parameter] public EventCallback OnDeleteClosed { get; set; }

    private string _tab = "info";
    private string _noteText = "";
    private string? _noteErr;
    private string? _posStopErr;
    private string? _posTargetErr;
    private bool _explainBusy;
    private string? _error;
    private bool _dirty;
    private bool _saving;
    private readonly Dictionary<string, string> _lotErrors = new();

    // Sell form state
    private decimal? _sellPrice;
    private decimal? _sellQty;
    private decimal? _sellFee;
    private decimal? _sellTax;
    private DateTime _sellDate = DateTime.Today;
    private string _sellNote = "";
    private string? _sellErr;
    private string _newTag = "";

    // Dividend form state
    private DateTime _divExDate = DateTime.Today;
    private DateTime? _divPayDate;
    private decimal? _divAmount;
    private int? _divQty;
    private string _divNote = "";
    private string? _divErr;
    private readonly Dictionary<string, string> _lotTagInput = new(StringComparer.OrdinalIgnoreCase);

    private decimal? PositionRefPrice =>
        Position.AvgBuy ?? Position.Buys.FirstOrDefault(b => b.Price > 0)?.Price;

    private BrokerLevelInputMode PositionStopMode
    {
        get => Position.StopLossMode ?? BrokerLevelInputMode.Price;
        set { Position.StopLossMode = value; ValidatePositionLevels(); }
    }

    private decimal? PositionStopInput
    {
        get => Position.StopLossInput ?? (Position.StopLossMode is null or BrokerLevelInputMode.Price ? Position.StopLoss : null);
        set { Position.StopLossInput = value; ValidatePositionLevels(); }
    }

    private BrokerLevelInputMode PositionTargetMode
    {
        get => Position.TargetPriceMode ?? BrokerLevelInputMode.Price;
        set { Position.TargetPriceMode = value; ValidatePositionLevels(); }
    }

    private decimal? PositionTargetInput
    {
        get => Position.TargetPriceInput ?? (Position.TargetPriceMode is null or BrokerLevelInputMode.Price ? Position.TargetPrice : null);
        set { Position.TargetPriceInput = value; ValidatePositionLevels(); }
    }

    private Task Changed()
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private Task TradeChanged()
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private void ValidatePositionLevels()
    {
        var prevStop = Position.StopLoss;
        var prevTarget = Position.TargetPrice;

        _posStopErr = null;
        _posTargetErr = null;
        var refPrice = PositionRefPrice;
        if (refPrice is not > 0)
        {
            _dirty = true;
            return;
        }

        if (BrokerLevelHelper.TryValidateStop(refPrice.Value, PositionStopMode, PositionStopInput, out var stop, out var stopErr))
            Position.StopLoss = stop;
        else
            _posStopErr = stopErr;

        if (BrokerLevelHelper.TryValidateTarget(refPrice.Value, PositionTargetMode, PositionTargetInput, out var target, out var targetErr))
            Position.TargetPrice = target;
        else
            _posTargetErr = targetErr;

        _dirty = true;

        if (Position.StopLoss != prevStop || Position.TargetPrice != prevTarget)
            _ = NotifyLevelsChangedAsync();
    }

    private async Task NotifyLevelsChangedAsync()
    {
        if (OnLevelsChanged.HasDelegate)
            await OnLevelsChanged.InvokeAsync();
    }

    private void ValidateLot(BrokerLot lot)
    {
        if (lot.Price is not > 0)
        {
            _lotErrors[lot.Id] = L["Trading_BrokerVal_PriceRequired"].Value;
            return;
        }

        if (!BrokerInputValidation.TryValidateQuantity(lot.Quantity, out var qtyErr))
        {
            _lotErrors[lot.Id] = L[qtyErr!].Value;
            return;
        }

        var stopMode = lot.StopLossMode ?? BrokerLevelInputMode.Price;
        var targetMode = lot.TargetPriceMode ?? BrokerLevelInputMode.Price;
        var stopInput = lot.StopLossInput ?? (stopMode == BrokerLevelInputMode.Price ? lot.StopLoss : null);
        var targetInput = lot.TargetPriceInput ?? (targetMode == BrokerLevelInputMode.Price ? lot.TargetPrice : null);

        if (!BrokerLevelHelper.TryValidateStop(lot.Price, stopMode, stopInput, out var resolvedStop, out var stopErr))
        {
            _lotErrors[lot.Id] = L[stopErr!].Value;
            return;
        }

        if (!BrokerLevelHelper.TryValidateTarget(lot.Price, targetMode, targetInput, out var resolvedTarget, out var targetErr))
        {
            _lotErrors[lot.Id] = L[targetErr!].Value;
            return;
        }

        lot.StopLossMode = stopInput is > 0 ? stopMode : null;
        lot.StopLossInput = stopInput is > 0 ? stopInput : null;
        lot.StopLoss = resolvedStop;
        lot.TargetPriceMode = targetInput is > 0 ? targetMode : null;
        lot.TargetPriceInput = targetInput is > 0 ? targetInput : null;
        lot.TargetPrice = resolvedTarget;

        _lotErrors.Remove(lot.Id);
        _ = LotChanged(lot);
    }

    private Task LotChanged(BrokerLot lot)
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private async Task RemoveLot(BrokerLot lot)
    {
        if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerConfirmDeleteLot"].Value))
            return;

        Position.Buys.Remove(lot);
        _lotErrors.Remove(lot.Id);
        await OnSync.InvokeAsync(new LotSyncAction("delete", lot));
    }

    private async Task AddSell()
    {
        _sellErr = null;

        if (_sellPrice is not > 0)
        {
            _sellErr = L["Trading_BrokerDetail_ValSellPrice"].Value;
            return;
        }
        if (_sellQty is not > 0)
        {
            _sellErr = L["Trading_BrokerDetail_ValSellQty"].Value;
            return;
        }

        var remaining = Position.RemainingQuantity ?? 0m;
        if (_sellQty.Value > remaining)
        {
            _sellErr = L["Trading_BrokerDetail_ValSellQtyExceed", BrokerFormat.Quantity(remaining)].Value;
            return;
        }

        var sell = new BrokerSell
        {
            SoldAt = _sellDate,
            Price = _sellPrice!.Value,
            Quantity = _sellQty,
            Fee = _sellFee is > 0 ? _sellFee : null,
            Tax = _sellTax is > 0 ? _sellTax : null,
            Note = string.IsNullOrWhiteSpace(_sellNote) ? null : _sellNote.Trim()
        };
        Position.Sells.Add(sell);

        _sellPrice = _sellQty = _sellFee = _sellTax = null;
        _sellNote = "";
        _sellDate = DateTime.Today;

        // Auto-close if no remaining quantity
        if (Position.RemainingQuantity is null or 0)
        {
            await OnSync.InvokeAsync(new SellSyncAction("create", sell));
            await OnClosed.InvokeAsync();
            return;
        }

        await OnSync.InvokeAsync(new SellSyncAction("create", sell));
    }

    private Task SellChanged(BrokerSell sell)
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private Task NoteChanged(BrokerNote note)
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private async Task RemoveSell(BrokerSell sell)
    {
        if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerDetail_ConfirmRemoveSell"].Value))
            return;

        Position.Sells.Remove(sell);
        await OnSync.InvokeAsync(new SellSyncAction("delete", sell));
    }

    private void OnTagInput(ChangeEventArgs e)
    {
        _newTag = e.Value?.ToString() ?? "";
    }

    private void OnTagKeydown(KeyboardEventArgs e)
    {
        if (e.Key is "Enter" or ",")
            _ = AddTag();
    }

    private async Task AddTag()
    {
        var tag = _newTag.Trim();
        if (string.IsNullOrEmpty(tag)) return;
        if (tag.Length > 30) tag = tag[..30];
        Position.Tags ??= [];
        if (!Position.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            Position.Tags.Add(tag);
        _newTag = "";
        _dirty = true;
        await InvokeAsync(StateHasChanged);
    }

    private async Task RemoveTag(string tag)
    {
        Position.Tags?.Remove(tag);
        _dirty = true;
        await InvokeAsync(StateHasChanged);
    }

    private void SetLotTagInput(string lotId, string value) => _lotTagInput[lotId] = value;

    private string GetLotTagInput(string lotId) => _lotTagInput.TryGetValue(lotId, out var v) ? v : "";

    private void OnLotTagKeydown(KeyboardEventArgs e, BrokerLot lot)
    {
        if (e.Key is "Enter" or ",")
            AddLotTag(lot);
    }

    private void AddLotTag(BrokerLot lot)
    {
        var lotId = lot.Id;
        if (!_lotTagInput.TryGetValue(lotId, out var raw)) return;
        var tag = raw.Trim();
        if (string.IsNullOrEmpty(tag)) return;
        if (tag.Length > 30) tag = tag[..30];
        lot.Tags ??= [];
        if (!lot.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            lot.Tags.Add(tag);
        _lotTagInput[lotId] = "";
        _dirty = true;
    }

    private void RemoveLotTag(BrokerLot lot, string tag)
    {
        lot.Tags?.Remove(tag);
        _dirty = true;
    }

    private async Task AddDividend()
    {
        _divErr = null;

        if (_divAmount is not > 0)
        {
            _divErr = L["Trading_BrokerDetail_ValDivAmount"].Value;
            return;
        }
        if (_divQty is not > 0)
        {
            _divErr = L["Trading_BrokerDetail_ValDivQty"].Value;
            return;
        }

        var dividend = new BrokerDividend
        {
            ExDate = _divExDate,
            PayDate = _divPayDate,
            AmountPerShare = _divAmount!.Value,
            Quantity = _divQty!.Value,
            Note = string.IsNullOrWhiteSpace(_divNote) ? null : _divNote.Trim()
        };
        Position.Dividends ??= [];
        Position.Dividends.Add(dividend);

        _divAmount = null;
        _divQty = null;
        _divNote = "";
        _divPayDate = null;
        _divExDate = DateTime.Today;
        _divErr = null;

        await OnSync.InvokeAsync(new DividendSyncAction("create", dividend));
    }

    private Task DividendChanged(BrokerDividend d)
    {
        _dirty = true;
        return Task.CompletedTask;
    }

    private async Task RemoveDividend(BrokerDividend d)
    {
        if (!await JS.InvokeAsync<bool>("tradingAuth.confirm", L["Trading_BrokerDetail_ConfirmRemoveDividend"].Value))
            return;
        Position.Dividends?.Remove(d);
        await OnSync.InvokeAsync(new DividendSyncAction("delete", d));
    }

    private async Task AddNote()
    {
        if (!BrokerInputValidation.TryValidateNote(_noteText, out var noteErr) || noteErr is not null)
        {
            _noteErr = noteErr is not null ? L[noteErr].Value : L["Trading_BrokerVal_NoteInvalid"].Value;
            return;
        }

        if (string.IsNullOrWhiteSpace(_noteText))
        {
            _noteErr = L["Trading_BrokerVal_NoteEmpty"].Value;
            return;
        }

        var note = new BrokerNote
        {
            At = DateTime.Now,
            Kind = BrokerNoteKind.Broker,
            Text = _noteText.Trim()
        };
        Position.Notes.Add(note);
        _noteText = "";
        _noteErr = null;
        _error = null;
        _tab = "notes";
        await OnSync.InvokeAsync(new NoteSyncAction("create", note));
    }

    private async Task RemoveNote(BrokerNote note)
    {
        Position.Notes.Remove(note);
        await OnSync.InvokeAsync(new NoteSyncAction("delete", note));
    }

    private async Task Delete() => await OnDeleted.InvokeAsync();

    private async Task Reopen() => await OnReopen.InvokeAsync();

    private async Task DeleteClosed() => await OnDeleteClosed.InvokeAsync();

    private async Task SaveAll()
    {
        if (!_dirty) return;

        ValidatePositionLevels();
        if (_posStopErr is not null || _posTargetErr is not null)
            return;

        _saving = true;
        try
        {
            // 1 API call — PUT full position, server syncs all nested in 1 transaction
            var action = new PositionSyncAction("update", Position);
            var ok = OnSyncAsync is not null
                ? await OnSyncAsync(action)
                : await InvokeSyncFallbackAsync(action);
            if (ok) _dirty = false;
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task<bool> InvokeSyncFallbackAsync(BrokerSyncAction action)
    {
        await OnSync.InvokeAsync(action);
        return true;
    }

    private async Task Explain(BrokerNote note)
    {
        if (string.IsNullOrWhiteSpace(note.Text))
        {
            _error = L["Trading_BrokerDetail_ValNoteEmpty"].Value;
            return;
        }

        _explainBusy = true;
        _error = null;
        try
        {
            var prior = string.Join("\n---\n",
                Position.Notes
                    .Where(n => n.Id != note.Id && !string.IsNullOrWhiteSpace(n.Text))
                    .OrderBy(n => n.At)
                    .Select(n => $"{n.At:g}: {n.Text}"));

            var prompt = BrokerPromptLibrary.ExplainNote(
                Position.Symbol,
                Position.Sector,
                Position.Status == BrokerPositionStatus.ChuaQuyet ? L["Trading_BrokerStatus_ChuaQuyet"].Value : L[BrokerStatusLabels.Vi(Position.Status)].Value,
                Position.AvgBuy?.ToString("N2"),
                Position.StopLoss?.ToString("N2") ?? "—",
                Position.TargetPrice?.ToString("N2") ?? "—",
                note.Text,
                string.IsNullOrWhiteSpace(prior) ? L["Trading_BrokerDetail_NoPriorNote"].Value : prior);

            var result = await Gemini.ExplainAsync(prompt);
            if (!string.IsNullOrEmpty(result.Error))
            {
                _error = result.Error;
                return;
            }

            if (string.IsNullOrWhiteSpace(result.Text))
            {
                _error = L["Trading_StockAiNoReply"];
                return;
            }

            note.AiExplain = result.Text;
            await OnSync.InvokeAsync(new NoteSyncAction("update", note));
        }
        catch (Exception ex)
        {
            _error = ex.Message;
        }
        finally
        {
            _explainBusy = false;
        }
    }
}
