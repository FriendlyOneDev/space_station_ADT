using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body.Events;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgerySystem
{
    private static readonly TimeSpan OpenWoundCheckInterval = TimeSpan.FromSeconds(1);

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
                RemCompDeferred<OperatedComponent>(uid);
        }
    }

    private void OnBleedModifier(Entity<OperatedComponent> ent, ref BleedModifierEvent args)
    {
        if (IsWoundOpen(ent.Comp))
            args.BleedReductionAmount = 0f;
    }

    private bool IsWoundOpen(OperatedComponent comp)
    {
        return TryGetGraph(comp, out var graph)
            && comp.CurrentNode != graph.StartNode
            && graph.PatientKind != OrganKind.Robotic;
    }
}
