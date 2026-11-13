using SpikeTime.AcceptanceTests.Fixtures;

namespace SpikeTime.AcceptanceTests.Connectivity;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PersistenceCollection : ICollectionFixture<PersistenceFixture>
{
    public const string Name = "Persistence";
}

[Collection(PersistenceCollection.Name)]
public sealed class PersistenceTests(PersistenceFixture fixture)
{
    [Fact]
    [Trait("Story", "US1")]
    public async Task ReadinessAndOrdinaryRestartsPreserveFixtureData()
    {
        for (var restart = 0; restart <= 3; restart++)
        {
            await fixture.CheckApiReadinessAsync();
            var actual = await fixture.ReadProbeAsync();
            Assert.Equal(fixture.ProbeId, actual.ProbeId);
            Assert.Equal(fixture.Payload, actual.Payload);

            if (restart < 3)
            {
                await fixture.RestartAsync();
            }
        }
    }
}
