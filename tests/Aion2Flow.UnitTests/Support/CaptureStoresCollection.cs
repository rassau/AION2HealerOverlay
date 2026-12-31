namespace Cloris.Aion2Flow.Tests.Support;

// The capture's static stores (HiddenCubes, NpcSight, PetProgress, GroupLeaves, PlayerPositions' sight, OwnStats, WorldBossTimes, Outland, BossCasts),
// which replays empty and map arrivals clear, DungeonCleared's count, which any parsed clear raises, and JoinRequests.Live, which
// any parsed join request fills: the windowless classes that fill, empty or count them run one after another, not side by
// side, so one's clearing can't take another's entries mid-test, nor one's clear land in another's count.
[CollectionDefinition(Name)]
public sealed class CaptureStoresCollection
{
    public const string Name = "Capture stores";
}
