using EddyBoomOver.Core.Level;
using EddyBoomOver.Core.Magic;
using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Audio;

public enum MusicTrackId
{
    WorldMap,
    Swamp,
    Beach,
    Hell,
    Boss,
}

public enum SfxId
{
    // Movement
    Jump,
    DoubleJump,
    Land,
    SpringBounce,
    DropThrough,

    // Combat
    BatSwing,
    BatWhack,
    BatClang,
    BatBonk,
    StompBounce,
    Shove,

    // Bombs & explosions
    FuseLit,
    TntPrime,
    DefuseSnip,
    DefuseNoKit,
    Explosion,
    Splash,
    GrenadeThrow,
    ReturnToSender,
    Pop,

    // Collectibles & progression
    GoldenKitten,
    Tacocat,
    DefuseKit,
    Checkpoint,
    LevelComplete,

    // Magic
    MagicPickup,
    PotionDrink,
    MagicCastGood,
    MagicCastBad,
    MagicHex,
    MagicFireball,
    GiantNoteWarn,
    GiantNoteCrush,
    MagicTeleport,
    MagicWearOff,
    MonsterCrunch,

    // Boss
    BossRoar,
    BossLaserTelegraph,
    BossLaserFire,
    BossStun,
    BossButtonZap,
    BossDefeat,

    // Death & respawn
    DeathCartoon,
    DeathBurn,
    DeathSplash,
    DeathChomp,
    Respawn,

    // Intro / title
    TitleFuse,
    TitleStinger,
    TitleStart,

    // UI & tips
    UiMove,
    UiConfirm,
    UiLocked,
    UiPause,
    UiUnpause,
    TipOpen,
    TipClose,
}

/// <summary>Selects the musical track matching each level theme and boss state (AU-02).</summary>
public static class MusicSelector
{
    public static MusicTrackId ForWorldMap => MusicTrackId.WorldMap;

    public static MusicTrackId ForLevel(LevelTheme theme, bool bossActive = false)
    {
        if (bossActive) return MusicTrackId.Boss;
        return theme switch
        {
            LevelTheme.Swamp => MusicTrackId.Swamp,
            LevelTheme.Beach => MusicTrackId.Beach,
            LevelTheme.Hell => MusicTrackId.Hell,
            _ => MusicTrackId.Swamp,
        };
    }
}

/// <summary>Maps gameplay enums to expressive cartoon SFX (AU-06).</summary>
public static class AudioEvents
{
    public static SfxId ForDeath(DeathCause cause) => cause switch
    {
        DeathCause.Toxic or DeathCause.Drowned or DeathCause.Octopus => SfxId.DeathSplash,
        DeathCause.Lava or DeathCause.Laser => SfxId.DeathBurn,
        DeathCause.Chomped => SfxId.DeathChomp,
        DeathCause.Explosion or DeathCause.Fall or DeathCause.BuffCat or DeathCause.Magic or DeathCause.Crushed => SfxId.DeathCartoon,
        _ => SfxId.DeathCartoon,
    };

    public static SfxId ForMagic(MagicEffect effect) => effect switch
    {
        MagicEffect.Hex => SfxId.MagicHex,
        MagicEffect.Fireball => SfxId.MagicFireball,
        MagicEffect.GiantNote => SfxId.GiantNoteWarn,
        MagicEffect.Recall => SfxId.MagicTeleport,
        MagicEffect.Monster or MagicEffect.Feather or MagicEffect.Turbo or MagicEffect.Mini or MagicEffect.Heart => SfxId.MagicCastGood,
        MagicEffect.Dizzy or MagicEffect.Boom or MagicEffect.Backfire => SfxId.MagicCastBad,
        _ => SfxId.MagicCastGood,
    };
}
