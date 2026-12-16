using BlazorComponentBus;
using BlazorWasmPortfolioGhAction.Events;
using BlazorWasmPortfolioGhAction.Shared.Model;
using BlazorWasmPortfolioGhAction.ViewModels;
using BlazorWasmPortfolioGhAction.ViewModels.Parameters;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace BlazorWasmPortfolioGhAction.Pages.DiagramPanelComponents;

public partial class DiagramParametersPanel
{
    [Inject]
    public ComponentBus Bus { get; set; } = default!;

    [Parameter]
    public DiagramParametersModel ParametersModel { get; set; } = new();

    private EditContext? _editContext;
    private ValidationMessageStore? _validationMessagesStore;
    private DiagramParametersViewModel _parametersViewModel = new();

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        _parametersViewModel = new DiagramParametersViewModel
        {
            Width = ParametersModel.Width.ToString(),
            Height = ParametersModel.Height.ToString(),
            GridStep = ParametersModel.GridStep.ToString(),
            ShowGrid = ParametersModel.ShowGrid
        };
        _editContext = new(_parametersViewModel);
        _validationMessagesStore = new(_editContext);
    }

    private static int ParseOrMin(string? s) => int.TryParse(s, out var n) ? n : DiagramParametersViewModel.MinPositiveInt;

    public void ChangeParameters()
    {
        var parametersModel = new DiagramParametersModel
        {
            Width = ParseOrMin(_parametersViewModel.Width),
            Height = ParseOrMin(_parametersViewModel.Height),
            GridStep = ParseOrMin(_parametersViewModel.GridStep),
            ShowGrid = _parametersViewModel.ShowGrid
        };
        Bus.Publish(new DiagramParametersChangedEvent { Parameters = parametersModel });
    }

    private void OnWidthChanged(ChangeEventArgs args) =>
        OnStringParameterChanged(args, new DiagramWidthParameter(_parametersViewModel));

    private void OnHeightChanged(ChangeEventArgs args) =>
        OnStringParameterChanged(args, new DiagramHeightParameter(_parametersViewModel));

    private void OnShowGridChanged(ChangeEventArgs args)
    {
        _parametersViewModel.ShowGrid = args.Value is not null && (bool)args.Value;
        ChangeParameters();
    }

    private void OnGridStepChanged(ChangeEventArgs args) =>
        OnStringParameterChanged(args, new DiagramGridStepParameter(_parametersViewModel));

    private void OnStringParameterChanged(ChangeEventArgs args, IStringParameter parameter)
    {
        if (_editContext == null || _validationMessagesStore == null)
        {
            return;
        }

        var fieldIdentifier = _editContext.Field(parameter.GetFieldName());
        _validationMessagesStore.Clear(fieldIdentifier);

        parameter.SetValue(args.Value?.ToString());
        try
        {
            _editContext.Validate();
        }
        catch (OverflowException)
        {
            _validationMessagesStore.Add(fieldIdentifier, parameter.GetCaption()
                + " causes an overflow");
            return;
        }

        var fieldIsValid = _editContext.IsValid(fieldIdentifier);
        if (fieldIsValid)
        {
            ChangeParameters();
        }
    }
}