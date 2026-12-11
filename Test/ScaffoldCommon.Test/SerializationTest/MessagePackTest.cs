using MessagePack;
using Scaffold.Serialization.MessagePackExtensions;

namespace ScaffoldCommon.Test.SerializationTest;

[MessagePackObject]
public class Data {
    [Key(0)]
    public string Name { get; set; }
}

public class MessagePackTest {
    private string filePath =
        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData.mp");

    [Fact]
    public void Write() {
        var ret = new Data() {
            Name = "test"
        }.WriteMessagePack(filePath);
        
        Assert.True(ret.IsOk);
    }
    
    [Fact]
    public void Read() {
        var ret = MessagePackSerialization.ReadMessagePack<Data>(filePath);
        
        Assert.True(ret.IsOk);
        Assert.Equal(ret.Unwrap().Name, "test");
    }
}