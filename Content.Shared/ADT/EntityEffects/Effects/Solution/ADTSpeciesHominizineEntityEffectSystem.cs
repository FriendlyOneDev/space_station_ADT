using Content.Shared.ADT.BloodTypes;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.EntityEffects.Effects.Solution;

public sealed partial class ADTSpeciesHominizineEntityEffectSystem : EntityEffectSystem<SolutionComponent, ADTSpeciesHominizine>
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    protected override void Effect(Entity<SolutionComponent> entity, ref EntityEffectEvent<ADTSpeciesHominizine> args)
    {
        var wanted = args.Effect.Amount * args.Scale;
        if (wanted <= FixedPoint2.Zero)
            return;

        foreach (var content in entity.Comp.Solution.Contents.ToArray())
        {
            if (SharedADTBloodTypeSystem.GetData(content.Reagent) is not { } data
                || !_proto.TryIndex(data.Species, out var species)
                || species.Hominizine is not { } product)
                continue;

            var converted = FixedPoint2.Min(wanted, content.Quantity);
            if (converted <= FixedPoint2.Zero)
                continue;

            _solutionContainer.RemoveReagent(entity, content.Reagent, converted);
            _solutionContainer.TryAddReagent(entity, product, converted, out _);
            return;
        }
    }
}

public sealed partial class ADTSpeciesHominizine : EntityEffectBase<ADTSpeciesHominizine>
{
    [DataField]
    public FixedPoint2 Amount = FixedPoint2.New(1);

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("entity-effect-guidebook-adt-species-hominizine");
}
