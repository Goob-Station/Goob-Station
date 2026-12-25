using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Spawner;

/// <summary>
/// Waits for player to get near before spawning mobs.
/// Can spawn different mobs based on thresholds.
/// Continues to spawn mobs once triggered until it can no longer do so.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MobSpawnerNodeComponent : Component
{
    /// <summary>
    /// What gets spawned until a stage overrides it.
    /// </summary>
    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    /// <summary>
    /// Damage thresholds, in ascending order.
    /// </summary>
    [DataField]
    public List<MobSpawnerNodeStage> Stages = new();

    /// <summary>
    /// Distance for player to wake it up.
    /// </summary>
    [DataField]
    public float ActivationRange = 8f;

    /// <summary>
    /// How often to look for players while dormant. Shouldn't be too expensive so don't make this too low of a number unless the entity is short lived.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Time between it waking up from a player being near and it doing its first spawn.
    /// </summary>
    [DataField]
    public TimeSpan ActivationDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Self explanatory.
    /// </summary>
    [DataField]
    public TimeSpan SpawnInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Self explanatory.
    /// </summary>
    [DataField]
    public int MobsPerSpawn = 1;

    /// <summary>
    /// Maximum amount of periodic spawns, no limit if you leave it null.
    /// </summary>
    [DataField]
    public int? MaxSpawns;

    /// <summary>
    /// Distance from node for mob to spawn. 0 just means it spawns on top of the spawner node.
    /// </summary>
    [DataField]
    public int SpawnRange = 1;

    /// <summary>
    /// Optional wake sound.
    /// </summary>
    [DataField]
    public SoundSpecifier? ActivateSound;

    /// <summary>
    /// Optional first damage hurt sound.
    /// </summary>
    [DataField]
    public SoundSpecifier? HurtSound;

    [DataField, AutoNetworkedField]
    public bool Active;

    [DataField, AutoNetworkedField]
    public bool Hurt;

    /// <summary>
    /// How many stages have been reached.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Stage;

    [DataField, AutoNetworkedField]
    public int SpawnCount;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextSpawn = TimeSpan.Zero;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck = TimeSpan.Zero;
}

[DataDefinition]
public sealed partial class MobSpawnerNodeStage
{
    /// <summary>
    /// Total damage needed to reach this stage.
    /// </summary>
    [DataField(required: true)]
    public FixedPoint2 Damage;

    /// <summary>
    /// New table to spawn from.
    /// </summary>
    [DataField]
    public EntityTableSelector? Table;

    /// <summary>
    /// How many times the table is rolled at once when this stage is reached. 0 for no wave.
    /// </summary>
    [DataField]
    public int WaveSize;

    [DataField]
    public SoundSpecifier? Sound;
}
