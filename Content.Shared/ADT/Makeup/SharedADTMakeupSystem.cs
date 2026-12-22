using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Makeup;

/// <summary>
/// Общая часть грима: нанесение маркингов на тело.
/// Клиенту она нужна, чтобы манекен в лобби выглядел так же, как персонаж при споне.
/// </summary>
public abstract class SharedADTMakeupSystem : EntitySystem
{
    /// <summary>
    /// Суффикс варианта маркинга под вид цели: ADTMakeupClown -> ADTMakeupClownVox.
    /// </summary>
    private static readonly Dictionary<string, string> SpeciesVariants = new()
    {
        ["Reptilian"] = "Reptilian",
        ["Vox"] = "Vox",
        ["Vulpkanin"] = "Vulpkanin",
        ["VulpkaninSpecies"] = "Vulpkanin",
    };

    [Dependency] protected readonly IPrototypeManager Proto = default!;
    [Dependency] protected readonly SharedVisualBodySystem VisualBody = default!;

    /// <summary>
    /// Наносит маркинг с учётом вида цели, ничего не запоминая: манекену в лобби снимать его нечем.
    /// </summary>
    public bool ApplyMarkingVisual(EntityUid target, ProtoId<MarkingPrototype> marking)
    {
        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return false;

        return SetMarking(target, ResolveVariant(marking, humanoid.Species), true);
    }

    /// <summary>
    /// Подбирает вариант маркинга под вид цели, если такой прототип есть.
    /// </summary>
    protected ProtoId<MarkingPrototype> ResolveVariant(ProtoId<MarkingPrototype> marking, ProtoId<SpeciesPrototype> species)
    {
        if (!SpeciesVariants.TryGetValue(species, out var suffix))
            return marking;

        var variant = marking + suffix;

        return Proto.HasIndex<MarkingPrototype>(variant) ? variant : marking;
    }

    /// <summary>
    /// Добавляет или снимает маркинг на слое, который выдаёт орган цели.
    /// </summary>
    protected bool SetMarking(EntityUid uid, ProtoId<MarkingPrototype> markingId, bool add)
    {
        if (!Proto.TryIndex(markingId, out var proto))
            return false;

        if (!VisualBody.TryGatherMarkingsData(uid, null, out _, out var data, out var applied))
            return false;

        foreach (var (category, markingData) in data)
        {
            if (!markingData.Layers.Contains(proto.BodyPart) || !applied.TryGetValue(category, out var layers))
                continue;

            if (!layers.TryGetValue(proto.BodyPart, out var list))
            {
                if (!add)
                    return false;

                list = new List<Marking>();
                layers[proto.BodyPart] = list;
            }

            var removed = list.RemoveAll(marking => marking.MarkingId == markingId) > 0;

            if (add)
                list.Add(proto.AsMarking());
            else if (!removed)
                return false;

            VisualBody.ApplyMarkings(uid, applied);
            return true;
        }

        return false;
    }
}
