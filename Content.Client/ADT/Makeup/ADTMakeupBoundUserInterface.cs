using Content.Shared.ADT.Makeup;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Makeup;

public sealed class ADTMakeupBoundUserInterface : BoundUserInterface
{
    [Dependency] private readonly IPrototypeManager _proto = default!;

    [ViewVariables]
    private ADTMakeupWindow? _window;

    public ADTMakeupBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ADTMakeupWindow>();
        _window.OnSelected += marking => SendMessage(new ADTMakeupSelectMessage(marking));

        if (EntMan.TryGetComponent<ADTMarkingItemComponent>(Owner, out var comp))
            _window.Populate(comp.Markings, _proto, EntMan.System<SpriteSystem>());
    }
}
