using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace DropMonkey.Input;

/// <summary>
/// One pointer for the whole game: the first finger on touch screens, the left mouse button
/// on Windows. Positions are already mapped to the virtual 720x1280 screen.
/// </summary>
public sealed class PointerInput
{
    private const float TapSlop = 24;
    private Vector2 _start;
    private Vector2 _last;
    private float _travel;
#if !ANDROID
    private int _wheel;
#endif
    private KeyboardState _keys;
    private KeyboardState _previousKeys;

    public bool Down { get; private set; }
    public bool Pressed { get; private set; }
    public bool Tapped { get; private set; }
    public Vector2 Position { get; private set; }
    public Vector2 Delta { get; private set; }
    public float Wheel { get; private set; }

    /// <summary>Reads touch, mouse and keyboard for this frame.</summary>
    /// <param name="toVirtual">Maps a window position to the virtual screen.</param>
    /// <param name="isActive">False while the window is in the background, to ignore the mouse.</param>
    public void Update(Func<Vector2, Vector2> toVirtual, bool isActive)
    {
        _previousKeys = _keys;
        _keys = Keyboard.GetState();
        bool wasDown = Down;
        Vector2? raw = null;

        TouchCollection touches = TouchPanel.GetState();
        foreach (TouchLocation touch in touches)
        {
            if (touch.State is TouchLocationState.Pressed or TouchLocationState.Moved)
            {
                raw = touch.Position;
                break;
            }
        }

#if !ANDROID
        MouseState mouse = Mouse.GetState();
        if (raw == null && isActive && mouse.LeftButton == ButtonState.Pressed)
        {
            raw = new Vector2(mouse.X, mouse.Y);
        }

        Wheel = (mouse.ScrollWheelValue - _wheel) / 120f;
        _wheel = mouse.ScrollWheelValue;
#endif

        Down = raw != null;
        Pressed = Down && !wasDown;
        Tapped = !Down && wasDown && _travel < TapSlop;
        Delta = Vector2.Zero;
        if (Down)
        {
            Position = toVirtual(raw!.Value);
            if (Pressed)
            {
                _start = _last = Position;
                _travel = 0;
            }

            Delta = Position - _last;
            _travel = Math.Max(_travel, Vector2.Distance(Position, _start));
            _last = Position;
        }
    }

    /// <summary>True on the frame a key goes down.</summary>
    public bool KeyPressed(Keys key) => _keys.IsKeyDown(key) && !_previousKeys.IsKeyDown(key);

    /// <summary>True while a key is held.</summary>
    public bool KeyDown(Keys key) => _keys.IsKeyDown(key);

    /// <summary>True when the pointer was tapped inside the rectangle this frame.</summary>
    public bool TappedIn(Rectangle r) => Tapped && r.Contains(Position);
}
