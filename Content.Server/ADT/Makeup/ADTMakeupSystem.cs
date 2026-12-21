using Content.Shared.ADT.Makeup;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Makeup;

public sealed class ADTMakeupSystem : EntitySystem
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

    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _userInterface = default!;
    [Dependency] private readonly SharedVisualBodySystem _visualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMarkingItemComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ADTMarkingItemComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<ADTMarkingItemComponent, ADTApplyMarkingDoAfterEvent>(OnApplyFinished);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, GetVerbsEvent<InteractionVerb>>(OnGetRemoveVerbs);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, ADTRemoveMarkingDoAfterEvent>(OnRemoveFinished);

        Subs.BuiEvents<ADTMarkingItemComponent>(ADTMakeupUiKey.Key,
            subs =>
            {
                subs.Event<ADTMakeupSelectMessage>(OnUiSelect);
                subs.Event<BoundUIClosedEvent>(OnUiClosed);
            });
    }

    private void OnAfterInteract(Entity<ADTMarkingItemComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return;

        args.Handled = true;

        if (ent.Comp.Markings.Count != 1)
        {
            SetTarget(ent, target);
            _userInterface.TryOpenUi(ent.Owner, ADTMakeupUiKey.Key, args.User);
            return;
        }

        StartApply(ent, target, humanoid.Species, ent.Comp.Markings[0], args.User);
    }

    private void OnBeforeUiOpen(Entity<ADTMarkingItemComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        SetTarget(ent, args.User);
    }

    private void OnUiClosed(Entity<ADTMarkingItemComponent> ent, ref BoundUIClosedEvent args)
    {
        SetTarget(ent, null);
    }

    private void OnUiSelect(Entity<ADTMarkingItemComponent> ent, ref ADTMakeupSelectMessage args)
    {
        if (ent.Comp.Target is not { } target || !ent.Comp.Markings.Contains(args.Marking))
            return;

        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return;

        if (!_interaction.InRangeUnobstructed(args.Actor, target))
            return;

        StartApply(ent, target, humanoid.Species, args.Marking, args.Actor);
        _userInterface.CloseUi(ent.Owner, ADTMakeupUiKey.Key, args.Actor);
    }

    private void SetTarget(Entity<ADTMarkingItemComponent> ent, EntityUid? target)
    {
        ent.Comp.Target = target;
        Dirty(ent);
    }

    private void StartApply(Entity<ADTMarkingItemComponent> ent, EntityUid target, ProtoId<SpeciesPrototype> species, ProtoId<MarkingPrototype> marking, EntityUid user)
    {
        var resolved = ResolveVariant(marking, species);

        if (!_proto.TryIndex(resolved, out var proto))
            return;

        if (ent.Comp.Consumable && TryGetOccupant(target, proto.BodyPart, out _))
        {
            _popup.PopupEntity(Loc.GetString("adt-marking-occupied"), ent.Owner, user);
            return;
        }

        var ev = new ADTApplyMarkingDoAfterEvent { Marking = resolved };
        var delay = target == user ? ent.Comp.Delay * 0.4 : ent.Comp.Delay;

        var doAfter = new DoAfterArgs(EntityManager, user, delay, ev, ent.Owner, target, ent.Owner)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
            BlockDuplicate = true,
            CancelDuplicate = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnApplyFinished(Entity<ADTMarkingItemComponent> ent, ref ADTApplyMarkingDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (!_proto.TryIndex<MarkingPrototype>(args.Marking, out var proto))
            return;

        if (TryGetOccupant(target, proto.BodyPart, out var occupant) && occupant != args.Marking)
        {
            if (ent.Comp.Consumable)
                return;

            SetMarking(target, occupant, false);

            if (TryComp<ADTAppliedMarkingsComponent>(target, out var previous))
                previous.Applied.Remove(occupant);
        }

        if (!AddMarking(target, args.Marking, ent.Comp.Consumable ? MetaData(ent.Owner).EntityPrototype?.ID ?? string.Empty : string.Empty))
            return;

        _popup.PopupEntity(Loc.GetString("adt-marking-applied", ("target", target)), target, args.User);

        if (ent.Comp.Consumable)
            QueueDel(ent.Owner);
    }

    private void OnGetRemoveVerbs(Entity<ADTAppliedMarkingsComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;

        foreach (var marking in ent.Comp.Applied.Keys)
        {
            if (!_proto.TryIndex(marking, out var proto) || !IsMarkingPresent(ent.Owner, marking, proto.BodyPart))
                continue;

            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString("adt-marking-remove-verb", ("name", Loc.GetString($"marking-{proto.ID}"))),
                Act = () => StartRemove(ent, marking, user),
            });
        }
    }

    private void StartRemove(Entity<ADTAppliedMarkingsComponent> ent, ProtoId<MarkingPrototype> marking, EntityUid user)
    {
        var ev = new ADTRemoveMarkingDoAfterEvent { Marking = marking };
        var delay = TimeSpan.FromSeconds(ent.Owner == user ? 1 : 2);

        var doAfter = new DoAfterArgs(EntityManager, user, delay, ev, ent.Owner, ent.Owner)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
            BlockDuplicate = true,
            CancelDuplicate = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnRemoveFinished(Entity<ADTAppliedMarkingsComponent> ent, ref ADTRemoveMarkingDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (!ent.Comp.Applied.Remove(args.Marking, out var itemProto))
            return;

        SetMarking(ent.Owner, args.Marking, false);
        Dirty(ent);

        if (!string.IsNullOrEmpty(itemProto))
        {
            var item = Spawn(itemProto, Transform(ent.Owner).Coordinates);
            _hands.PickupOrDrop(args.User, item);
        }

        _popup.PopupEntity(Loc.GetString("adt-marking-removed", ("target", ent.Owner)), ent.Owner, args.User);

        if (ent.Comp.Applied.Count == 0)
            RemCompDeferred<ADTAppliedMarkingsComponent>(ent.Owner);
    }

    /// <summary>
    /// Наносит маркинг с учётом вида цели. Используется при споне на роль.
    /// </summary>
    public bool ApplyMarking(EntityUid target, ProtoId<MarkingPrototype> marking, EntProtoId? item = null)
    {
        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return false;

        return AddMarking(target, ResolveVariant(marking, humanoid.Species), item ?? string.Empty);
    }

    /// <summary>
    /// Наносит маркинг и запоминает его, чтобы работала верба снятия.
    /// </summary>
    private bool AddMarking(EntityUid target, ProtoId<MarkingPrototype> marking, EntProtoId item)
    {
        if (!SetMarking(target, marking, true))
            return false;

        var applied = EnsureComp<ADTAppliedMarkingsComponent>(target);
        applied.Applied[marking] = item;
        Dirty(target, applied);

        return true;
    }

    /// <summary>
    /// Ищет уже нанесённый этой системой маркинг на том же слое.
    /// </summary>
    private bool TryGetOccupant(EntityUid target, HumanoidVisualLayers layer, out ProtoId<MarkingPrototype> existing)
    {
        existing = default;

        if (!TryComp<ADTAppliedMarkingsComponent>(target, out var applied))
            return false;

        var stale = new List<ProtoId<MarkingPrototype>>();
        var found = false;

        foreach (var marking in applied.Applied.Keys)
        {
            if (!_proto.TryIndex(marking, out var proto) || proto.BodyPart != layer)
                continue;

            if (!IsMarkingPresent(target, marking, layer))
            {
                stale.Add(marking);
                continue;
            }

            if (found)
                continue;

            existing = marking;
            found = true;
        }

        foreach (var marking in stale)
            applied.Applied.Remove(marking);

        if (stale.Count > 0)
            Dirty(target, applied);

        return found;
    }

    /// <summary>
    /// Проверяет, висит ли маркинг на теле: его могли снять мимо этой системы.
    /// </summary>
    private bool IsMarkingPresent(EntityUid target, ProtoId<MarkingPrototype> marking, HumanoidVisualLayers layer)
    {
        if (!_visualBody.TryGatherMarkingsData(target, null, out _, out _, out var applied))
            return false;

        foreach (var layers in applied.Values)
        {
            if (!layers.TryGetValue(layer, out var list))
                continue;

            foreach (var entry in list)
            {
                if (entry.MarkingId == marking)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Подбирает вариант маркинга под вид цели, если такой прототип есть.
    /// </summary>
    private ProtoId<MarkingPrototype> ResolveVariant(ProtoId<MarkingPrototype> marking, ProtoId<SpeciesPrototype> species)
    {
        if (!SpeciesVariants.TryGetValue(species, out var suffix))
            return marking;

        var variant = marking + suffix;

        return _proto.HasIndex<MarkingPrototype>(variant) ? variant : marking;
    }

    /// <summary>
    /// Добавляет или снимает маркинг на слое, который выдаёт орган цели.
    /// </summary>
    private bool SetMarking(EntityUid uid, ProtoId<MarkingPrototype> markingId, bool add)
    {
        if (!_proto.TryIndex(markingId, out var proto))
            return false;

        if (!_visualBody.TryGatherMarkingsData(uid, null, out _, out var data, out var applied))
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

            _visualBody.ApplyMarkings(uid, applied);
            return true;
        }

        return false;
    }
}
