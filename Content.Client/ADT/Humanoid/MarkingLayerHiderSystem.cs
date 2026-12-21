using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Humanoid;

public sealed class MarkingLayerHiderSystem : EntitySystem
{
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public void SetHiddenByOrgan(EntityUid body, EntityUid organ, List<Marking> applied)
    {
        var wanted = new HashSet<HumanoidVisualLayers>();
        foreach (var marking in applied)
        {
            if (!_marking.TryGetMarking(marking, out var proto) || proto.HidesLayers == null)
                continue;

            wanted.UnionWith(proto.HidesLayers);
        }

        var comp = CompOrNull<MarkingLayerHiderComponent>(body);

        if (comp == null)
        {
            if (wanted.Count == 0)
                return;

            comp = AddComp<MarkingLayerHiderComponent>(body);
        }

        var touched = new HashSet<HumanoidVisualLayers>(wanted);

        foreach (var (layer, organs) in comp.HiddenBy)
        {
            if (organs.Remove(organ))
                touched.Add(layer);
        }

        foreach (var layer in wanted)
        {
            if (!comp.HiddenBy.TryGetValue(layer, out var organs))
            {
                organs = new HashSet<EntityUid>();
                comp.HiddenBy[layer] = organs;
            }

            organs.Add(organ);
        }

        foreach (var layer in touched)
        {
            Refresh(body, comp, layer);

            if (wanted.Contains(layer))
                ShowHidingMarkings(body, applied, layer);
        }
    }

    /// <summary>
    /// Возвращает видимость маркингам, которые сами прячут этот слой: парик прячет антенны на своём же слое.
    /// </summary>
    private void ShowHidingMarkings(EntityUid body, List<Marking> applied, HumanoidVisualLayers layer)
    {
        foreach (var marking in applied)
        {
            if (!_marking.TryGetMarking(marking, out var proto) || proto.HidesLayers?.Contains(layer) != true)
                continue;

            foreach (var sprite in proto.Sprites)
            {
                if (sprite is not SpriteSpecifier.Rsi rsi)
                    continue;

                if (_sprite.LayerMapTryGet(body, $"{proto.ID}-{rsi.RsiState}", out var index, false))
                    _sprite.LayerSetVisible(body, index, true);
            }
        }
    }

    private void Refresh(EntityUid body, MarkingLayerHiderComponent comp, HumanoidVisualLayers layer)
    {
        var hiddenByMarking = comp.HiddenBy.TryGetValue(layer, out var organs) && organs.Count > 0;

        if (!hiddenByMarking)
            comp.HiddenBy.Remove(layer);

        var hiddenByClothing = CompOrNull<HideableHumanoidLayersComponent>(body)?.HiddenLayers is { } clothingLayers
            && clothingLayers.ContainsKey(layer);

        var visible = !hiddenByMarking && !hiddenByClothing;

        if (_sprite.LayerMapTryGet(body, layer, out var index, false))
            _sprite.LayerSetVisible(body, index, visible);

        var ev = new HumanoidLayerVisibilityChangedEvent(layer, visible);
        RaiseLocalEvent(body, ref ev);
    }
}
