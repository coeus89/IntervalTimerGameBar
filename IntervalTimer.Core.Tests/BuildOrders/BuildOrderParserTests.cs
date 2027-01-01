using IntervalTimer.Core.BuildOrders;
using Xunit;

namespace IntervalTimer.Core.Tests.BuildOrders
{
    public class BuildOrderParserTests
    {
        internal const string SampleJson = @"{
  ""name"": ""Sample"",
  ""civilization"": ""English"",
  ""author"": ""Tester"",
  ""source"": ""https://aoe4guides.com/builds/abc123"",
  ""build_order"": [
    {
      ""age"": 1,
      ""population_count"": -1,
      ""villager_count"": 6,
      ""time"": ""0:20"",
      ""resources"": { ""food"": 6, ""wood"": 0, ""gold"": 0, ""stone"": 0, ""builder"": -1 },
      ""notes"": [ ""6 on @resource/sheep.webp@"" ]
    },
    {
      ""age"": 2,
      ""population_count"": 16,
      ""villager_count"": 16,
      ""time"": ""2:25"",
      ""resources"": { ""food"": 8, ""wood"": 4, ""gold"": 4, ""stone"": 0 },
      ""notes"": [ ""@age/age_2.png@ Age up -> @building_economy/house.png@"" ]
    }
  ]
}";

        [Fact]
        public void Parse_reads_overlay_fields_and_icon_notes()
        {
            var result = BuildOrderParser.Parse(SampleJson);

            Assert.True(result.Success, string.Join("; ", result.Errors));
            Assert.Equal("Sample", result.BuildOrder.Name);
            Assert.Equal("English", result.BuildOrder.CivilizationLabel);
            Assert.Equal("Tester", result.BuildOrder.Author);
            Assert.Equal(2, result.BuildOrder.Steps.Count);
            Assert.Equal(6, result.BuildOrder.Steps[0].VillagerCount);
            Assert.Equal(-1, result.BuildOrder.Steps[0].PopulationCount);
            Assert.Equal(20, result.BuildOrder.Steps[0].TimeSeconds);
            Assert.Equal(145, result.BuildOrder.Steps[1].TimeSeconds);
            Assert.Contains("@resource/sheep.webp@", result.BuildOrder.Steps[0].Notes[0]);
        }

        [Fact]
        public void Parse_accepts_civilization_list_and_optional_fields()
        {
            var json = @"{
              ""name"": ""Multi"",
              ""civilization"": [""French"", ""Jeanne d'Arc""],
              ""build_order"": [{
                ""age"": -1,
                ""population_count"": -1,
                ""villager_count"": 6,
                ""resources"": { ""food"": 6, ""wood"": 0, ""gold"": 0, ""stone"": 0 },
                ""notes"": [""Start""]
              }]
            }";

            var result = BuildOrderParser.Parse(json);
            Assert.True(result.Success, string.Join("; ", result.Errors));
            Assert.Equal(2, result.BuildOrder.Civilizations.Count);
            Assert.Equal(-1, result.BuildOrder.Steps[0].TimeSeconds);
            Assert.Equal(-1, result.BuildOrder.Steps[0].Resources.Builder);
        }

        [Fact]
        public void Parse_reports_errors_instead_of_throwing()
        {
            var result = BuildOrderParser.Parse("{ not json");
            Assert.False(result.Success);
            Assert.NotEmpty(result.Errors);
        }

        [Fact]
        public void Parse_missing_build_order_is_an_error()
        {
            var result = BuildOrderParser.Parse(@"{ ""name"": ""X"", ""civilization"": ""English"" }");
            Assert.False(result.Success);
            Assert.Contains(result.Errors, e => e.Contains("build_order"));
        }

        [Fact]
        public void Parse_ignores_extra_aoe4guides_fields()
        {
            var json = SampleJson.Replace("\"author\": \"Tester\",",
                "\"author\": \"Tester\", \"video\": \"https://example\", \"season\": \"Season 7\",");
            var result = BuildOrderParser.Parse(json);
            Assert.True(result.Success, string.Join("; ", result.Errors));
        }

        [Theory]
        [InlineData("0:00", 0)]
        [InlineData("2:25", 145)]
        [InlineData("10:05", 605)]
        [InlineData("5:99", 399)]
        [InlineData("2:5", 125)]
        [InlineData("", -1)]
        [InlineData("abc", -1)]
        [InlineData("1:2:3", -1)]
        [InlineData("1:", -1)]
        [InlineData(":20", -1)]
        [InlineData("1:2a", -1)]
        public void Time_parser_matches_digits_only_rule(string text, int expected)
        {
            Assert.Equal(expected, BuildOrderTime.ParseToSeconds(text));
        }
    }
}
