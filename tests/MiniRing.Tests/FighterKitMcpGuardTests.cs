using System.Runtime.InteropServices;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

[TestClass]
public sealed class FighterKitMcpGuardTests
{
#pragma warning disable SYSLIB1054
    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string newName, string existingName, IntPtr securityAttributes);
#pragma warning restore SYSLIB1054

    [TestMethod]
    public void RejectsHardLinkedOutputWithoutChangingOtherName()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Inconclusive("The Windows hard-link guard is Windows-specific."); }
        var root = Path.Combine(Path.GetTempPath(), "vgv-mcp-hardlink-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "vgv-mcp-hardlink-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(outside);
        try
        {
            var source = Path.Combine(outside, "source.zip");
            var target = Path.Combine(root, "target.zip");
            File.WriteAllText(source, "keep");
            Assert.IsTrue(CreateHardLink(target, source, IntPtr.Zero), $"CreateHardLink failed: {Marshal.GetLastWin32Error()}");
            var error = Assert.ThrowsExactly<KitException>(() =>
                FighterMcpGuard.Validate("pack", "unknown", [("root", root), ("out", target)], CancellationToken.None));
            Assert.AreEqual("link", error.Code);
            Assert.AreEqual("keep", File.ReadAllText(source));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(outside, recursive: true);
        }
    }
    [TestMethod]
    public void RejectsExistingOutputAndPackageLinks()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv-mcp-links-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "vgv-mcp-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(outside);
        try
        {
            Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "mcp-link", "--from", "akira").Code);
            var outsideFile = Path.Combine(outside, "target.zip");
            File.WriteAllText(outsideFile, "keep");
            var outputLink = Path.Combine(root, "mcp-link.zip");
            try { File.CreateSymbolicLink(outputLink, outsideFile); }
            catch (Exception e) when (e is UnauthorizedAccessException or PlatformNotSupportedException or IOException)
            {
                Assert.Inconclusive("Symbolic links are unavailable on this host: " + e.Message);
            }
            var error = Assert.ThrowsExactly<KitException>(() =>
                FighterMcpGuard.Validate("pack", "mcp-link", [("root", root), ("out", outputLink)], CancellationToken.None));
            Assert.AreEqual("link", error.Code);
            Assert.AreEqual("keep", File.ReadAllText(outsideFile));

            File.Delete(outputLink);
            var card = Path.Combine(root, "mcp-link", "card");
            Directory.CreateSymbolicLink(card, outside);
            error = Assert.ThrowsExactly<KitException>(() =>
                FighterMcpGuard.Validate("check", "mcp-link", [("root", root)], CancellationToken.None));
            Assert.AreEqual("link", error.Code);
            Assert.IsFalse(File.Exists(Path.Combine(outside, "check.json")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(outside, recursive: true);
        }
    }
}
