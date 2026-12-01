namespace Cloris.Aion2Flow.Tests.Support;

// The capture's static stores (HiddenCubes, NpcSight, PetProgress): the windowless classes that fill and empty them run one
// after another, not side by side, so one's clearing can't take another's entries mid-test.
[CollectionDefinition(Name)]
public sealed class CaptureStoresCollection
{
    public const string Name = "Capture stores";
}
