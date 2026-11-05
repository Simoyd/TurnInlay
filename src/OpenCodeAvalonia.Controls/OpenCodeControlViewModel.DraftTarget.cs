using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private bool _draftTargetDirty;
    private bool _allowVariantPicker;
    private readonly Dictionary<string, OpenCodeModelSelection?> _agentDraftModels = new(StringComparer.Ordinal);
    public OpenCodeModelSelection? DraftModel { get; private set; }
    public string? DraftAgent { get; private set; }
    public long DraftTargetRevision { get; private set; }

    internal void SelectDraftModel(OpenCodeModelSelection model)
    {
        DraftModel = model;
        _draftTargetDirty = true;
        DraftTargetRevision++;
        if (DraftAgent is not null) _agentDraftModels[DraftAgent] = model;
        ApplyDraftTarget();
    }

    internal void SelectDraftVariant(string? variant)
    {
        if (DraftModel is not null) SelectDraftModel(DraftModel with { Variant = variant });
    }

    internal void SelectDraftAgent(OpenCodeAgentOption agent)
    {
        if (DraftAgent is not null) _agentDraftModels[DraftAgent] = DraftModel;
        DraftAgent = agent.Name;
        DraftModel = _agentDraftModels.TryGetValue(agent.Name, out var remembered) ? remembered
            : agent.DefaultModel is { } model ? model with { Variant = agent.DefaultVariant } : DraftModel;
        _draftTargetDirty = true;
        DraftTargetRevision++;
        ApplyDraftTarget();
    }

    internal void AcceptDraftTarget(long revision)
    {
        if (revision == DraftTargetRevision) _draftTargetDirty = false;
    }

    internal void ResetDraftTarget()
    {
        // Uncommitted picker edits belong to the unfinished composer, including a failed/restarted owner.
        if (_draftTargetDirty) return;
        _draftTargetDirty = false;
        DraftModel = null;
        DraftAgent = null;
        _agentDraftModels.Clear();
        DraftTargetRevision++;
    }

    private void ReconcileDraftTarget(OpenCodeSessionCapabilities capabilities)
    {
        if (!_draftTargetDirty)
        {
            DraftModel = capabilities.CurrentModel;
            DraftAgent = capabilities.CurrentAgent;
        }
    }

    private void ApplyDraftTarget()
    {
        SelectedModelProvider = AvailableModelProviders.FirstOrDefault(provider => provider.ProviderId == DraftModel?.ProviderId);
        SyncProviderModels(SelectedModelProvider?.ProviderId);
        SelectedModel = AvailableModels.FirstOrDefault(model => model.ProviderId == DraftModel?.ProviderId && model.ModelId == DraftModel?.ModelId);
        SyncVariants(SelectedModel?.Variants ?? [], DraftModel?.Variant);
        SelectedAgent = AvailablePrimaryAgents.FirstOrDefault(agent => agent.Name == DraftAgent);
        ShowVariantPicker = _allowVariantPicker && SelectedModel?.Variants.Count > 0;
    }
}
