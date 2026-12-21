using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class LocalPackageTests
{
    // Resolve paths from the checkout, independently of the build output directory.
    static string ProjectRoot([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source), "..", ".."));

    static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));

    [TestCase("com.ked.command-executor", "ked-command-executor", "Ked.CommandExecutor")]
    [TestCase("com.ked.progression", "ked-progression-runtime", "Ked.Progression")]
    public void UnityAndDotNetUseTheSameLocalPackage(string id, string repository, string folder)
    {
        var root = ProjectRoot();
        var packages = Path.Combine(root, "Packages");
        var manifest = Read(Path.Combine(packages, "manifest.json"));
        var entry = Read(Path.Combine(packages, "packages-lock.json"))["dependencies"][id];
        var relative = $"../../{repository}/Assets/{folder}";
        var package = Read(Path.Combine(packages, relative, "package.json"));

        Assert.That((string)manifest["dependencies"][id], Is.EqualTo("file:" + relative));
        Assert.That(manifest["testables"].Values<string>(), Does.Contain(id));
        Assert.That((string)package["name"], Is.EqualTo(id));
        Assert.That((string)entry["source"], Is.EqualTo("local"));
        Assert.That((int)entry["depth"], Is.Zero);
        Assert.That((string)entry["version"], Is.EqualTo("file:" + relative));
        Assert.That(JToken.DeepEquals(entry["dependencies"], package["dependencies"]), Is.True);
        Assert.That(Directory.Exists(Path.Combine(root, "Assets", folder)), Is.False);
        Assert.That(File.Exists(Path.Combine(root, "Assets", folder + ".meta")), Is.False);
    }
}
