using Content.Shared.Humanoid.Markings;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Makeup;

/// <summary>
/// Наносит маркинги при споне на роль.
/// </summary>
public sealed partial class ADTApplyMarkingSpecial : JobSpecial
{
    [DataField(required: true)]
    public List<ProtoId<MarkingPrototype>> Markings = new();

    /// <summary>
    /// Предмет, который вернётся при снятии маркинга, если он есть.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<MarkingPrototype>, EntProtoId> Items = new();

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        var makeup = entMan.System<ADTMakeupSystem>();

        foreach (var marking in Markings)
            makeup.ApplyMarking(mob, marking, Items.GetValueOrDefault(marking));
    }
}
