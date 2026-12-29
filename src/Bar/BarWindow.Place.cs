using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Место вдоль края. Center - середина программ стоит посередине экрана, Left и Right - бар прижат к началу или к концу. У бокового края это верх и низ.</summary>
enum BarPlace { Center, Left, Right }

// Где на экране стоит весь бар. Его тащат за «Пуск», на отпускании он садится в ближайшее из трёх мест.
sealed partial class BarWindow
{
    readonly Spring shift = new(0); // сколько бар ещё не доехал до места
    float? held; // левый край, пока бар держат мышью

    public bool Moving => wave.Moving || shift.Moving || groups.Exists(g => g.Moving);

    /// <summary>Бар едет: под стеклом нужна вся полоса экрана, а не только место вокруг островков.</summary>
    bool Traveling => held != null || shift.Moving;

    /// <summary>Просвет у края экрана: такой же, как под баром, но не меньше шага сетки.</summary>
    static float Side => MathF.Max(Metrics.Pad, Settings.Current.BarGap / Zoom);

    /// <summary>Левый край первого островка прямо сейчас.</summary>
    float Now
    {
        get
        {
            var (left, width) = Span(g => g.Width);
            return held ?? Math.Clamp(left + shift.Value, 0, MathF.Max(0, Long - width));
        }
    }

    /// <summary>Где островок встанет, когда бар доедет: туда открываются панели и ныряют окна.</summary>
    float RestOf(IslandGroup g) => g.X - (held == null ? shift.Value : 0);

    float LeftFor(BarPlace place, Func<IslandGroup, float> size, float width)
    {
        // Середина экрана - середина программ, а не всего бара.
        var before = groups.TakeWhile(g => g != appGroup).Sum(g => size(g) + Metrics.Gap) + size(appGroup) / 2;
        var left = place switch
        {
            BarPlace.Left => Side,
            BarPlace.Right => MathF.Max(Side, Long - width - Side),
            _ => Math.Clamp(Long / 2 - before, Metrics.Gap, MathF.Max(Metrics.Gap, Long - width - Metrics.Gap)),
        };
        return MathF.Round(left * Scale) / Scale; // на целый пиксель, иначе текст замылится
    }

    /// <summary>Один кадр: островки растут, бар доезжает до места.</summary>
    public void Step(float dt)
    {
        if (!Moving) return;
        if (wave.Moving)
        {
            wave.Step(dt);
            Spread();
            if (!shift.Moving && !groups.Exists(g => g.Moving)) return; // островки стоят, стекло не трогаем
        }
        var traveled = Traveling;
        groups.ForEach(g => g.Step(dt));
        shift.Step(dt);
        PlaceGroups();
        if (traveled && !Traveling) SyncBackdrop(); // полоса под стеклом снова узкая, лишние окна не нужны
    }

    /// <summary>Взяли бар мышью. Возвращает его левый край.</summary>
    public float HoldBar()
    {
        Dive.Stop(); // окно летело бы туда, где островка уже нет
        held = Now;
        shift.Jump();
        PlaceGroups();
        SyncBackdrop();
        return held.Value;
    }

    /// <param name="px">Где мышь: у чужого края бар переедет туда.</param>
    public void DragBar(float left, Vector2 px)
    {
        if (held == null) return;
        AimEdge(px);
        held = Math.Clamp(left, Side, MathF.Max(Side, Long - Span(g => g.Width).Width - Side));
        PlaceGroups();
    }

    public void DropBar()
    {
        if (held is not { } from || MoveToEdge()) return;
        var width = Span(g => g.TargetWidth).Width;
        // Широкому бару ехать почти некуда, и места совпадают: тогда остаёмся при своём.
        var nearest = Enum.GetValues<BarPlace>()
            .OrderBy(p => MathF.Abs(LeftFor(p, g => g.TargetWidth, width) - from)).ThenBy(p => p != Settings.Current.BarPlace).First();
        if (nearest != Settings.Current.BarPlace)
        {
            Settings.Current.BarPlace = nearest;
            Settings.Current.Save();
        }
        BarHost.PlaceChanged();
    }

    /// <summary>Доехать до места из настроек оттуда, где бар стоит сейчас.</summary>
    public void Settle()
    {
        var from = groups[0].X;
        held = null;
        shift.From(from - Span(g => g.Width).Left);
        SyncApps(); // у края программ помещается больше, чем по центру
    }

    /// <summary>Точка над кнопкой «Пуск». null - бар по центру, и «Пуск» открывается посреди экрана.</summary>
    public Anchor? StartAnchor => Settings.Current.BarPlace == BarPlace.Center ? null : AnchorOf(groups[0].Items[0]);
}

sealed partial class BarHost
{
    /// <summary>Бар переставили. Едет на всех мониторах сразу.</summary>
    public static void PlaceChanged()
    {
        Dive.Stop();
        current!.bars.ForEach(b => b.Settle());
    }
}
