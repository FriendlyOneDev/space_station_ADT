using Content.Shared.DoAfter;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Makeup;

/// <summary>
/// Предмет наносит маркинг на цель. Снимается вербой на цели.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTMarkingItemComponent : Component
{
    /// <summary>
    /// Доступные варианты. Если больше одного, нужный выбирается в интерфейсе.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public List<ProtoId<MarkingPrototype>> Markings = new();

    /// <summary>
    /// Цель, открывшая интерфейс. Нужна для проверки сообщений интерфейса.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Предмет исчезает при нанесении и возвращается при снятии маркинга.
    /// </summary>
    [DataField]
    public bool Consumable;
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
public enum ADTMakeupUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ADTMakeupSelectMessage : BoundUserInterfaceMessage
{
    public ADTMakeupSelectMessage(string marking)
    {
        Marking = marking;
    }

    public string Marking { get; }
}

[Serializable, NetSerializable]
public sealed partial class ADTApplyMarkingDoAfterEvent : SimpleDoAfterEvent
{
    [DataField(required: true)]
    public string Marking = default!;
}

[Serializable, NetSerializable]
public sealed partial class ADTRemoveMarkingDoAfterEvent : SimpleDoAfterEvent
{
    [DataField(required: true)]
    public string Marking = default!;
}
