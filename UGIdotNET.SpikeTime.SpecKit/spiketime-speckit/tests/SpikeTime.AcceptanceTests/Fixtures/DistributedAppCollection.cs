namespace SpikeTime.AcceptanceTests.Fixtures;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DistributedAppCollection : ICollectionFixture<DistributedAppFixture>
{
    public const string Name = "Distributed App";
}
