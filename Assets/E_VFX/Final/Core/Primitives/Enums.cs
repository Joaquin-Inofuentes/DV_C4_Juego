// VFXFinal · WP-10 · contrato v1
namespace DaVinci.VFXFinal.Core
{
    /// <summary>Tipo de entidad de juego.</summary>
    public enum EntityKind
    {
        Unknown = 0,
        Player = 1,
        Soldier = 2,
        Enemy = 3,
        Ally = 4,
        Destructible = 5,
        Flammable = 6,
        Prop = 7,
    }

    /// <summary>Material de una superficie: decide partículas, sonido y decals de un impacto.</summary>
    public enum SurfaceKind
    {
        Dirt = 0,
        Grass = 1,
        Wood = 2,
        Concrete = 3,
        Metal = 4,
        Glass = 5,
        Flesh = 6,
        Water = 7,
        Snow = 8,
    }

    /// <summary>Origen del daño.</summary>
    public enum DamageKind
    {
        Bullet = 0,
        Explosion = 1,
        Fire = 2,
        Melee = 3,
        Fall = 4,
    }

    /// <summary>Tipo de explosión.</summary>
    public enum ExplosionKind
    {
        Shell = 0,
        Grenade = 1,
        Incendiary = 2,
        Barrel = 3,
    }

    /// <summary>Tipo de granada.</summary>
    public enum GrenadeKind
    {
        Incendiary = 0,
        Fragmentation = 1,
    }

    /// <summary>Tema del nivel (decide atmósfera y clima).</summary>
    public enum LevelTheme
    {
        Forest = 0,
        City = 1,
    }

    /// <summary>Precipitación del clima.</summary>
    public enum PrecipitationKind
    {
        None = 0,
        Rain = 1,
        Ash = 2,
    }

    /// <summary>Categoría del contorno estilo L4D2. Los valores 1 a 6 son los índices de color de la feature de outline.</summary>
    public enum OutlineCategory
    {
        None = 0,
        Ally = 1,
        Item = 2,
        Weapon = 3,
        Objective = 4,
        Enemy = 5,
        EnemyElite = 6,
    }

    /// <summary>Ciclo de vida del soldado: Vivo, Golpeado, Cayendo, Muerto, Disolviendo, Retirado.</summary>
    public enum SoldierState
    {
        Alive = 0,
        Hit = 1,
        Falling = 2,
        Dead = 3,
        Dissolving = 4,
        Gone = 5,
    }

    /// <summary>Color del humo de señal.</summary>
    public enum SignalColor
    {
        Red = 0,
        Green = 1,
        Yellow = 2,
        Violet = 3,
    }

    /// <summary>Sonidos que puede pedir un <c>SoundCue</c> (los clips los asigna la tabla de sonidos de la vista).</summary>
    public enum SoundId
    {
        None = 0,
        ShellWhistle = 1,
        ExplosionNear = 2,
        ExplosionFar = 3,
        GrenadeBounce = 4,
        FireLoop = 5,
        GlassBreak = 6,
        BulletImpact = 7,
        Collapse = 8,
        Flare = 9,
        RainLoop = 10,
    }
}
