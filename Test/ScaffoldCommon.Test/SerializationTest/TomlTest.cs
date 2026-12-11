using Scaffold.Serialization.TOMLExtensions;

namespace ScaffoldCommon.Test.SerializationTest;

public class TomlTest {
    public class Data {
        public string Data1 { get; set; }
    }

    private string filePath =
        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData.toml");

    public class Settings {
        public string Name { get; set; } = "";
        public Data Data { get; set; }
    }

    [Fact]
    public void Write() {
        var ret = TomlSerialization.WriteToml(new Settings() {
            Name = "Test",
            Data = new Data() {
                Data1 = "Data1"
            }
        }, filePath);
        Assert.True(ret.IsOk);
    }

    [Fact]
    public void Read() {
        var ret = TomlSerialization.ReadToml<Settings>(filePath).Unwrap();
        Assert.Equal("Test", ret.Name);
    }

    [Fact]
    public void StringRoundTrip() {
        var text = new Settings { Name = "示例" }.ToTomlString().Unwrap();
        Assert.Equal("示例", text.TomlToModel<Settings>().Unwrap().Name);
    }

    [Fact]
    public void FileRoundTrip() {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.toml");
        try {
            Assert.True(new Settings { Name = "配置" }.WriteToml(path).IsOk);
            Assert.Equal("配置", TomlSerialization.ReadToml<Settings>(path).Unwrap().Name);
        }
        finally {
            File.Delete(path);
        }
    }

    [Fact]
    public void InvalidTomlReturnsError() {
        Assert.False("name = [".TomlToModel<Settings>().IsOk);
    }
}