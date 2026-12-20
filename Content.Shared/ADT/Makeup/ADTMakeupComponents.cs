using Content.Shared.DoAfter;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Makeup;

/// <summary>
/// Предмет наносит маркинг на цель и расходуется. Снимается вербой на цели.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ADTMarkingItemComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MarkingPrototype> Marking;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);
}

/// <summary>
/// Маркинги, нанесённые предметами: маркинг -> прототип предмета, который вернётся при снятии.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTAppliedMarkingsComponent : Component
{
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<MarkingPrototype>, EntProtoId> Applied = new();
}

[Serializable, NetSerializable]
public sealed partial class ADTApplyMarkingDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ADTRemoveMarkingDoAfterEvent : SimpleDoAfterEvent
{
    [DataField(required: true)]
    public string Marking = default!;
}
