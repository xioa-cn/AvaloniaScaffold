using Scaffold.Serialization.IniExtensions;

namespace ScaffoldCommon.Test.SerializationTest;

public class IniTest {
    private string filePath =
        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData.ini");

    [Fact]
    public void ReadTest() {
        var ret = IniSerialization.ReadKey(filePath, "key", "key");

        Assert.True(ret.IsOk);
        var result = ret.Unwrap();
        Assert.Equal(result, "value1");
    }


    [Fact]
    public void Test() {
        var ret = IniSerialization.WriteIni(filePath,
            new Dictionary<string, Dictionary<string, string>>() {
                {
                    "key", new Dictionary<string, string>() {
                        { "key", "value1" }
                    }
                }, {
                    "key1", new Dictionary<string, string>() {
                        { "key1", "value你好" }
                    }
                }
            }
        );
        Assert.True(ret.IsOk);
    }
}