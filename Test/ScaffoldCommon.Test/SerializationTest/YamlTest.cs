using Scaffold.Serialization.YAMLExtensions;

namespace ScaffoldCommon.Test.SerializationTest;

public class YamlTest {
    public class Data {
        public string Data1 { get; set; }
    }
    
    public class Settings {
        public string Name { get; set; } = "";
        public int[] Ports { get; set; } = [];
        public Data Data { get; set; }
    }
    private string filePath =
        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData.yml");

    [Fact]
    public void Write() {
        var ret = YamlSerialization.WriteYaml(new Settings() {
            Name = "Test",
            Ports =  new[] { 80, 443 },
            Data = new Data() {
                Data1 = "Data1"
            }
        }, filePath);
        Assert.True(ret.IsOk);
    }

    [Fact]
    public void Read() {
        var ret = YamlSerialization.ReadYaml<Settings>(filePath).Unwrap();
        Assert.Equal("Test", ret.Name);
    }

    [Fact]
    public void StringRoundTrip() {
        var settings = "Name: 示例\nPorts:\n  - 80\n  - 443".YamlToModel<Settings>().Unwrap();
        var copy = settings.ToYamlString().Unwrap().YamlToModel<Settings>().Unwrap();
        Assert.Equal("示例", copy.Name);
        Assert.Equal(new[] { 80, 443 }, copy.Ports);
    }

    [Fact]
    public void FileRoundTrip() {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.yaml");
        try {
            Assert.True(new Settings { Name = "配置" }.WriteYaml(path).IsOk);
            Assert.Equal("配置", YamlSerialization.ReadYaml<Settings>(path).Unwrap().Name);
        } finally {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("Ports: [")]
    [InlineData("null")]
    public void InvalidOrNullYamlReturnsError(string yaml) {
        Assert.False(yaml.YamlToModel<Settings>().IsOk);
    }
}
