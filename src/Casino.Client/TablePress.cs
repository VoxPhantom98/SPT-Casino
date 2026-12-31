namespace Roulette.Client;

internal sealed class TablePress
{
    private int cell = -1;
    private int button;
    internal void Reset() { cell = -1; button = 0; }

    // 1 places, -1 lifts, 0 cancels or awaits release. Consume before the request.
    internal int Step(int hit, bool leftDown, bool rightDown, bool leftUp, bool rightUp)
    {
        if ((leftDown || leftUp) && (rightDown || rightUp))
        {
            Reset();
            return 0;
        }
        if (leftDown || rightDown)
        {
            if (button != 0 || hit < 0) { Reset(); return 0; }
            cell = hit;
            button = leftDown ? 1 : -1;
        }
        if (!leftUp && !rightUp) return 0;
        int result = cell == hit && button == (leftUp ? 1 : -1) ? button : 0;
        Reset();
        return result;
    }
}
