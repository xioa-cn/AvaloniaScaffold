using Scaffold.Common.Utils.Factories;

namespace Scaffold.Common.Utils.Signal;

public partial class SignalAlong {
    [BuilderFactory]
    public SignalAlong() : this(null) { }

    [BuilderFactory]
    public SignalAlong(bool? initialState) => OldState = initialState;

    public bool? OldState { get; private set; }
    public bool? NewState { get; private set; }
    
    public Edge State => (OldState, NewState) switch {
        (false, false) => Edge.False,
        (false, true) => Edge.Rising,
        (true, false) => Edge.Falling,
        (true, true) => Edge.True,
        _ => Edge.None
    };

    public void Update(bool state) {
        OldState = NewState ?? OldState;
        NewState = state;
    }
}