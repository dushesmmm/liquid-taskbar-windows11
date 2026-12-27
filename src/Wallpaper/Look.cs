namespace WindowsBar.Wallpaper;

/// <summary>Auto - у каждой песни свой фон.</summary>
enum WallScene { Silk, Liquid, Peaks, Drops, Aurora, Orbit, Reeded, Dunes, Everest, Auto }
enum WallGlass { Clear, Frost, Thick, None }
enum WallPlate { Classic, Cover, Slim, Clock }
/// <summary>Сколько видеокарты можно брать. Still - фон стоит и перерисовывается только при смене песни.</summary>
enum WallMotion { Smooth, Calm, Still }
/// <summary>Joined - одна картина на все мониторы, фон перетекает с одного на другой.</summary>
enum WallScreens { Main, All, Joined }
/// <summary>На каком мониторе часы и песня. Other - на всех, кроме главного.</summary>
enum WallPlateOn { Main, Other, All, None }
/// <summary>Насколько мелко и как часто считать фон, чтобы разницу не было видно.</summary>
static class WallCost
{
    /// <summary>Половина ширины, на которую хватает рисунка, в высотах экрана. У шёлка дальше кончаются лепестки, у капель и дисков пустой фон, остальные тянутся сколько угодно.</summary>
    public static float Reach(WallScene scene) => scene switch
    {
        WallScene.Silk => 1.12f,
        WallScene.Drops or WallScene.Reeded => 1.3f,
        WallScene.Orbit => 1.45f,
        WallScene.Dunes or WallScene.Everest => 1.6f,
        _ => 9,
    };

    /// <param name="light">Слабая видеокарта.</param>
    public static (float Detail, int Rate) Of(WallScene scene, WallMotion motion, bool light)
    {
        if (motion == WallMotion.Still) return (1, 30); // кадров почти нет, экономить не на чем
        var soft = scene is WallScene.Silk or WallScene.Liquid or WallScene.Aurora; // без мелких деталей
        if (motion == WallMotion.Smooth) return light ? (soft ? 0.6f : 0.75f, 30) : (soft ? 0.6f : 1, 48);
        // У капель и рифлей резкий край на гладком фоне: на 20-36 кадрах видно, как он прыгает. Остальное ползёт медленно, а мелкие детали гор мылить нельзя.
        return scene is WallScene.Drops or WallScene.Reeded ? (light ? 0.75f : 0.9f, light ? 36 : 48) : (soft ? 0.5f : light ? 0.75f : 1, 24);
    }
}

/// <summary>Что лежит под названием песни.</summary>
enum WallTrack { Bars, Time, Wave, None }
