using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Prototypes.Effects;

[Serializable, NetSerializable]
public sealed partial class FilterBloodEffect : SurgeryStepEffect
{
    [DataField]
    public LocId Popup = "surgery-effect-blood-filtered";

    public override void Apply(EntityUid patient, EntityUid? surgeon, EntityUid? usedItem, IEntityManager entityManager)
    {
        if (!entityManager.TryGetComponent<BloodstreamComponent>(patient, out var bloodstream)
            || bloodstream.BloodSolution is not { } bloodSolution)
            return;

        var solutionContainer = entityManager.System<SharedSolutionContainerSystem>();
        var blood = bloodstream.BloodReferenceSolution.Contents.Select(x => x.Reagent.Prototype).ToHashSet();
        var filtered = false;

        foreach (var content in bloodSolution.Comp.Solution.Contents.ToArray())
        {
            if (blood.Contains(content.Reagent.Prototype))
                continue;

            solutionContainer.RemoveReagent(bloodSolution, content.Reagent, content.Quantity);
            filtered = true;
        }

        if (bloodstream.MetabolitesSolution is { } metabolites)
        {
            foreach (var content in metabolites.Comp.Solution.Contents.ToArray())
            {
                solutionContainer.RemoveReagent(metabolites, content.Reagent, content.Quantity);
                filtered = true;
            }
        }

        if (filtered)
            entityManager.System<SharedPopupSystem>().PopupEntity(Loc.GetString(Popup), patient, patient, PopupType.Medium);
    }
}
