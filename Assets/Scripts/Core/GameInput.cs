using UnityEngine;

public enum GameAction { Jump, Dash, Attack, Heal, Interact, Pause }

/// <summary>
/// Все кнопки игры в одном месте — те же, что в превью:
///   ← → / A D — бег, ↑ ↓ / W S — направление удара
///   Space / Z / K — прыжок        Shift / C / L — рывок
///   X / J — удар                  F / H (держать) — лечение
///   W / ↑ у скамейки — отдых      Esc / P — пауза
/// Клавиши — физические (KeyCode), поэтому работают и в русской раскладке.
/// Автотест (SmokeTest) может сам «нажимать» кнопки через Press/Release и задавать оси через SimX/SimY.
/// </summary>
public static class GameInput
{
    static readonly KeyCode[][] keys =
    {
        new[] { KeyCode.Space, KeyCode.Z, KeyCode.K },                     // Jump
        new[] { KeyCode.LeftShift, KeyCode.RightShift, KeyCode.C, KeyCode.L }, // Dash
        new[] { KeyCode.X, KeyCode.J },                                    // Attack
        new[] { KeyCode.F, KeyCode.H },                                    // Heal
        new[] { KeyCode.W, KeyCode.UpArrow },                              // Interact
        new[] { KeyCode.Escape, KeyCode.P },                               // Pause
    };

    const int Count = 6;
    static readonly bool[] simHeld = new bool[Count], pendingDown = new bool[Count], pendingUp = new bool[Count];
    static readonly int[] downFrame = new int[Count], upFrame = new int[Count];

    /// <summary>Подставленные автотестом оси (null — читать клавиатуру).</summary>
    public static float? SimX, SimY;

    public static float X => SimX ?? Input.GetAxisRaw("Horizontal");
    public static float Y => SimY ?? Input.GetAxisRaw("Vertical");

    public static bool Held(GameAction a)
    {
        if (simHeld[(int)a]) return true;
        foreach (var k in keys[(int)a]) if (Input.GetKey(k)) return true;
        return false;
    }

    public static bool Down(GameAction a)
    {
        int i = (int)a;
        if (pendingDown[i]) { pendingDown[i] = false; downFrame[i] = Time.frameCount; }
        if (downFrame[i] == Time.frameCount && Time.frameCount > 0) return true;
        foreach (var k in keys[i]) if (Input.GetKeyDown(k)) return true;
        return false;
    }

    public static bool Up(GameAction a)
    {
        int i = (int)a;
        if (pendingUp[i]) { pendingUp[i] = false; upFrame[i] = Time.frameCount; }
        if (upFrame[i] == Time.frameCount && Time.frameCount > 0) return true;
        foreach (var k in keys[i]) if (Input.GetKeyUp(k)) return true;
        return false;
    }

    // ---- для автотеста
    public static void Press(GameAction a) { int i = (int)a; simHeld[i] = true; pendingDown[i] = true; pendingUp[i] = false; }
    public static void Release(GameAction a) { int i = (int)a; if (!simHeld[i]) return; simHeld[i] = false; pendingUp[i] = true; }

    public static void ResetSimulation()
    {
        SimX = SimY = null;
        for (int i = 0; i < Count; i++)
        {
            simHeld[i] = pendingDown[i] = pendingUp[i] = false;
            downFrame[i] = upFrame[i] = -1;
        }
    }
}
