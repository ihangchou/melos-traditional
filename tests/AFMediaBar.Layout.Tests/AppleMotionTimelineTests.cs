using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class AppleMotionTimelineTests
{
    private static byte[] Pack(string name,params byte[][] parts)
    {
        var result=new byte[8+parts.Sum(p=>p.Length)];
        BinaryPrimitives.WriteInt32BigEndian(result,result.Length);
        Encoding.ASCII.GetBytes(name).CopyTo(result,4);
        int pos=8;
        foreach(var p in parts){p.CopyTo(result,pos);pos+=p.Length;}
        return result;
    }

    private static byte[] UInt32(uint value)
    {
        var data=new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(data,value);return data;
    }

    private static byte[] VideoMoov()
    {
        var info=Pack("mdia",Pack("mdhd",new byte[12],UInt32(30)),Pack("hdlr",new byte[8],"vide"u8.ToArray()));
        return Pack("moov",Pack("trak",Pack("tkhd",new byte[12],UInt32(1)),info));
    }

    private static byte[] Fragment(uint bases,bool wide)
    {
        var data=wide?new byte[12]:new byte[8];
        if(wide){data[0]=1;BinaryPrimitives.WriteUInt64BigEndian(data.AsSpan(4),bases);}
        else BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4),bases);
        return Pack("moof",Pack("traf",Pack("tfhd",new byte[4],UInt32(1)),Pack("tfdt",data),Pack("trun",new byte[8])));
    }

    private static byte[] Fixture(uint t1,uint t2,bool wide,bool indexed=false) =>
        Pack("ftyp","isom"u8.ToArray()).Concat(VideoMoov())
            .Concat(indexed?Pack("sidx",new byte[12]):[])
            .Concat(Fragment(t1,wide)).Concat(Pack("mdat",[17,11,33]))
            .Concat(Fragment(t2,wide)).Concat(Pack("mdat",[29,48,19])).ToArray();

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void RebasesBothClockWidthsAndOnlyChangesTheDecodeTimestamps(bool wide)
    {
        byte[] clip=Fixture(300,381,wide);
        Assert.IsTrue(AppleMotionTimeline.TryNormalize(clip,out double shift));
        Assert.AreEqual(10d,shift,.0001);
        CollectionAssert.AreEqual(Fixture(0,81,wide),clip);
        Assert.IsTrue(AppleMotionTimeline.TryNormalize(clip,out shift));
        Assert.AreEqual(0d,shift);
    }

    [TestMethod]
    public void LeavesClassicCoversAloneAndRejectsUnsafeVariableTimelines()
    {
        byte[] classic=Pack("ftyp","isom"u8.ToArray()).Concat(VideoMoov()).Concat(Pack("mdat",[91,45])).ToArray();
        byte[] original=(byte[])classic.Clone();
        Assert.IsTrue(AppleMotionTimeline.TryNormalize(classic,out double shift));
        Assert.AreEqual(0d,shift);
        CollectionAssert.AreEqual(original,classic);
        byte[] indexed=Fixture(300,381,true,indexed:true);
        byte[] badOrder=Fixture(500,350,true);
        Assert.IsFalse(AppleMotionTimeline.TryNormalize(indexed,out _));
        Assert.IsFalse(AppleMotionTimeline.TryNormalize(badOrder,out _));
        CollectionAssert.AreEqual(Fixture(300,381,true,indexed:true),indexed);
        CollectionAssert.AreEqual(Fixture(500,350,true),badOrder);
    }

    [TestMethod]
    public void CanPrepareEveryActualCachedCoverWhenFixturesAreSupplied()
    {
        string? folder=Environment.GetEnvironmentVariable("MELOS_REAL_MOTION_FOLDER");
        if(!Directory.Exists(folder))return;
        string? sample=Environment.GetEnvironmentVariable("MELOS_REBASED_MOTION_SAMPLE");
        var covers=Directory.GetFiles(folder,"*.mp4").Where(f=>AppleMotionCatalog.IsCacheKey(Path.GetFileNameWithoutExtension(f))).ToArray();
        Assert.IsTrue(covers.Length>=3);
        int rebased=0;
        foreach(var path in covers)
        {
            byte[] data=File.ReadAllBytes(path);
            Assert.IsTrue(AppleMotionTimeline.TryNormalize(data,out double shift),Path.GetFileName(path));
            if(shift>0)
            {
                rebased++;
                if(sample is not null&&!File.Exists(sample))File.WriteAllBytes(sample,data);
            }
            Assert.IsTrue(AppleMotionTimeline.TryNormalize(data,out double secondShift));
            Assert.AreEqual(0d,secondShift);
        }
        Console.WriteLine($"Verified {covers.Length} cached motion covers; {rebased} had a non-zero first frame.");
    }
}
