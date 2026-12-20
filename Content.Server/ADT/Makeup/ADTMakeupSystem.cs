using Content.Shared.ADT.Makeup;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Makeup;

public sealed class ADTMakeupSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedVisualBodySystem _visualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMarkingItemComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ADTMarkingItemComponent, ADTApplyMarkingDoAfterEvent>(OnApplyFinished);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ADTAppliedMarkingsComponent, ADTRemoveMarkingDoAfterEvent>(OnRemoveFinished);
    }

    private void OnAfterInteract(Entity<ADTMarkingItemComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<HumanoidProfileComponent>(target))
            return;

        args.Handled = true;

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new ADTApplyMarkingDoAfterEvent(), ent.Owner, target, ent.Owner)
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

        if (!SetMarking(target, ent.Comp.Marking, true))
            return;

        var applied = EnsureComp<ADTAppliedMarkingsComponent>(target);
        applied.Applied[ent.Comp.Marking] = MetaData(ent.Owner).EntityPrototype?.ID ?? string.Empty;
        Dirty(target, applied);

        _popup.PopupEntity(Loc.GetString("adt-marking-applied", ("target", target)), target, args.User);
        QueueDel(ent.Owner);
    }

    private void OnGetVerbs(Entity<ADTAppliedMarkingsComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;

        foreach (var marking in ent.Comp.Applied.Keys)
        {
            if (!_proto.TryIndex(marking, out var proto))
                continue;

            var name = Loc.GetString($"marking-{proto.ID}");

            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString("adt-marking-remove-verb", ("name", name)),
                Act = () => StartRemove(ent, marking, user),
            });
        }
    }

    private void StartRemove(Entity<ADTAppliedMarkingsComponent> ent, ProtoId<MarkingPrototype> marking, EntityUid user)
    {
        var ev = new ADTRemoveMarkingDoAfterEvent { Marking = marking };

        var doAfter = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(2), ev, ent.Owner, ent.Owner)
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
