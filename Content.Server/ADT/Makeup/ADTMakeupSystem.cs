using Content.Shared.ADT.Makeup;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction;
using Content.Shared.Popups;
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
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedVisualBodySystem _visualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMarkingItemComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ADTMarkingItemComponent, GetVerbsEvent<Verb>>(OnGetSelectVerbs);
        SubscribeLocalEvent<ADTMarkingItemComponent, ADTApplyMarkingDoAfterEvent>(OnApplyFinished);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, GetVerbsEvent<InteractionVerb>>(OnGetRemoveVerbs);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, ADTRemoveMarkingDoAfterEvent>(OnRemoveFinished);
    }

    private void OnAfterInteract(Entity<ADTMarkingItemComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return;

        args.Handled = true;

        var selected = ent.Comp.Markings.Count == 1 ? ent.Comp.Markings[0] : ent.Comp.Selected;

        if (selected is not { } marking)
        {
            _popup.PopupEntity(Loc.GetString("adt-marking-not-selected"), ent.Owner, args.User);
            return;
        }

        var ev = new ADTApplyMarkingDoAfterEvent { Marking = ResolveVariant(marking, humanoid.Species) };
        var delay = target == args.User ? ent.Comp.Delay * 0.4 : ent.Comp.Delay;

        var doAfter = new DoAfterArgs(EntityManager, args.User, delay, ev, ent.Owner, target, ent.Owner)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
            BlockDuplicate = true,
            CancelDuplicate = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnGetSelectVerbs(Entity<ADTMarkingItemComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanInteract || !args.CanAccess || ent.Comp.Markings.Count < 2)
            return;

        var category = new VerbCategory("adt-marking-select-category", null);

        foreach (var marking in ent.Comp.Markings)
        {
            if (!_proto.TryIndex(marking, out var proto))
                continue;

            var user = args.User;
            var entity = ent;

            args.Verbs.Add(new Verb
            {
                Category = category,
                Text = Loc.GetString($"marking-{proto.ID}"),
                Priority = marking == ent.Comp.Selected ? 1 : 0,
                Act = () =>
                {
                    entity.Comp.Selected = marking;
                    _popup.PopupEntity(Loc.GetString("adt-marking-selected", ("name", Loc.GetString($"marking-{proto.ID}"))), entity.Owner, user);
                },
            });
        }
    }

    private void OnApplyFinished(Entity<ADTMarkingItemComponent> ent, ref ADTApplyMarkingDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (!SetMarking(target, args.Marking, true))
            return;

        var applied = EnsureComp<ADTAppliedMarkingsComponent>(target);
        applied.Applied[args.Marking] = ent.Comp.Consumable ? MetaData(ent.Owner).EntityPrototype?.ID ?? string.Empty : string.Empty;
        Dirty(target, applied);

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
            if (!_proto.TryIndex(marking, out var proto))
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
