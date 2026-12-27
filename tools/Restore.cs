// Build-time only. Resolve the complete net462 dependency set from the
// NuGet flat container without requiring the NuGet CLI or an SDK installation.
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

internal static class Restore {
    static string Digest(byte[] bytes) {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
    }

    static void Get(string id, string version, string assembly, string packageDigest, string fileDigest) {
        string output = Path.Combine("build", assembly);
        if (File.Exists(output) && Digest(File.ReadAllBytes(output)) == fileDigest) return;
        string name = id + "." + version + ".nupkg";
        string path = Path.Combine("build", "nuget", name);
        bool cached = File.Exists(path);
        byte[] package;
        if (cached) package = File.ReadAllBytes(path);
        else {
            Console.WriteLine("Restoring " + name);
            string url = "https://api.nuget.org/v3-flatcontainer/" + id + "/" + version + "/" + name;
            using (var web = new WebClient()) package = web.DownloadData(url);
        }
        using (var sha = SHA512.Create())
            if (Convert.ToBase64String(sha.ComputeHash(package)) != packageDigest)
                throw new InvalidDataException("Invalid SHA-512 for " + name + ". Check build/nuget and retry.");
        using (var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        using (var dll = new MemoryStream()) {
            using (var stream = zip.GetEntry("lib/net462/" + assembly).Open()) stream.CopyTo(dll);
            byte[] data = dll.ToArray();
            if (Digest(data) != fileDigest) throw new InvalidDataException("Invalid SHA-256 for " + assembly);
            if (!cached) File.WriteAllBytes(path, package);
            File.WriteAllBytes(output, data);
        }
    }

    static int Main() {
        try {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Directory.CreateDirectory("build/nuget");
            Get("materialdesignthemes", "5.4.0", "MaterialDesignThemes.Wpf.dll",
                "TLSKYtLDz4AHJFdp1hzbnunxSADq5/Vx2OIjel8YWcJKiJugYTONj9mCILMhRu0hdldRMNZdFDMKsLvg/goaDA==",
                "35AC0781E9069CD704998E20899ACA939D22C38C7505C202765AC48BF39EE471");
            Get("materialdesigncolors", "5.4.0", "MaterialDesignColors.dll",
                "BseIBLjA2X7B/gNUdDzGo9811HrZf4h7nzzivqH0OQVlUlGzL763yJDtLix94+28gpWihwfBzflFi9t31sB5Pg==",
                "A382B005FD2A2A9A3774BEE7FF13A07314E99AF616EF0517BB94D36BC200FE6E");
            Get("microsoft.xaml.behaviors.wpf", "1.1.142", "Microsoft.Xaml.Behaviors.dll",
                "VmdQmWPP4rXX8F+aMVHMc4Z23xn/yNljMEuuc1kUGPVy0BHgPzt/AqofW6Gp6daufoxjBVO3dMiYIlVx/tb1oQ==",
                "7D365F17C1AE3F3135DB73C3E76CEDF40B175DEEC7771969AABC4ACEC9CF7AE6");
            return 0;
        } catch (Exception e) {
            Console.Error.WriteLine("UI restore failed. " + e.Message);
            return 1;
        }
    }
}
