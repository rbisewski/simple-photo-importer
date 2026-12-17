using PhotoImporter.Core;

namespace PhotoImporter.Core.Tests;

public class DeviceIdsTests
{
    private const string InterfacePath = @"\\?\usb#vid_18d1&pid_4ee1#1a2b3c4d#{6ac27878-a6fa-4155-ba85-f98f491d4f33}";

    [Theory]
    [InlineData(InterfacePath)]
    [InlineData(@"\\?\USB#VID_18D1&PID_4EE1#1A2B3C4D#{6AC27878-A6FA-4155-BA85-F98F491D4F33}")]
    [InlineData(@"USB\VID_18D1&PID_4EE1\1A2B3C4D")]
    public void Matches_same_device(string other) => Assert.True(DeviceIds.Same(InterfacePath, other));

    [Theory]
    [InlineData(@"USB\VID_18D1&PID_4EE1\99999999")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_other_or_missing_ids(string? other) => Assert.False(DeviceIds.Same(InterfacePath, other));
}
