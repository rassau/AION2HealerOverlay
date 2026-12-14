using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The boss bars (BossFocusDisplayBuilder): a boss gets one once a player has hit it, in every scope, so a helper copy that
// only ever hit someone gets none (Atiel's six copies in a Transcendence run, 13 Dec 2026, each had a bar of its own).
public sealed class BossFocusDisplayBuilderTests
{
    [Fact]
    public void A_Boss_Gets_A_Bar_Once_A_Player_Hit_It_Not_For_Hitting_A_Player()
    {
        SceneBossFocusSnapshot[] bosses = [Boss(900_002), Boss(900_003)];
        // The players' hits by boss, as the scene sums them: the boss took some, its copy 900_003 none.
        BossDamageContribution[] hits = [new(900_002, 300, 400, 4_000)];
        var groups = new List<BossFocusDisplayGroup>();

        foreach (var scope in Enum.GetValues<CombatantStatisticsScope>())
        {
            BossFocusDisplayBuilder.Build(bosses, hits, null, scope, static id => id == 300, groups);
            Assert.Equal(900_002, Assert.Single(groups).Representative.InstanceId);
        }

        BossFocusDisplayBuilder.Build(bosses, [], null, CombatantStatisticsScope.All, static _ => true, groups);
        Assert.Empty(groups);

        static SceneBossFocusSnapshot Boss(int id) =>
            new() { InstanceId = id, Kind = NpcKind.Boss, Hp = 1_000, MaxHp = 1_000, LastObservedAtMilliseconds = 5_000, HasHp = true, HasMaxHp = true };
    }
}
