using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body.Components;
using Content.Shared.Movement.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgerySystem
{
    private static readonly TimeSpan OpenWoundCheckInterval = TimeSpan.FromSeconds(1);
    private const float OpenWoundMoveBleed = 1f;
    private const float OpenWoundMoveThreshold = 0.01f;

    private TimeSpan _nextOpenWoundCheck;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_gameTiming.CurTime < _nextOpenWoundCheck)
            return;

        _nextOpenWoundCheck = _gameTiming.CurTime + OpenWoundCheckInterval;

        var query = EntityQueryEnumerator<OperatedComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.GraphId == null && !IsBusy(comp))
            {
                RemCompDeferred<OperatedComponent>(uid);
                continue;
            }

            BleedOnMove(uid, comp);
        }
    }

    private void BleedOnMove(EntityUid uid, OperatedComponent comp)
    {
        if (!TryComp<InputMoverComponent>(uid, out var mover)
            || !mover.HasDirectionalMovement
            || !TryComp<PhysicsComponent>(uid, out var physics)
            || physics.LinearVelocity.LengthSquared() < OpenWoundMoveThreshold
            || !IsWoundOpen(comp)
            || !TryComp<BloodstreamComponent>(uid, out var bloodstream))
            return;

        _bloodstream.TryModifyBleedAmount((uid, bloodstream), OpenWoundMoveBleed);
    }

    private bool IsWoundOpen(OperatedComponent comp)
    {
        return TryGetGraph(comp, out var graph)
            && comp.CurrentNode != graph.StartNode
            && graph.PatientKind != OrganKind.Robotic;
    }
}
