using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

internal static class Program
{
    private const long GitHubMaxAsset = 2147483648L; // 2 GiB
    private const long DefaultPartSize = 1073741824L; // 1 GiB
    private const int BufferSize = 4 * 1024 * 1024;

    private sealed class Options
    {
        public string ObbPath;
        public string OutputDir;
        public string GitHubUser = "TU_USUARIO";
        public string GitHubRepo = "pvz2-hexius-obb";
        public string Tag = "obb-502-v1";
        public int Version = 1;
        public long PartSize = DefaultPartSize;
        public bool ManifestOnly;
        public bool Force;
        public bool Help;
    }

    private sealed class PartInfo
    {
        public string Name;
        public long Size;
        public string Sha256;
    }

    private static int Main(string[] args)
    {
        try
        {
            Options opt = ParseArgs(args);
            if (opt.Help)
            {
                PrintHelp();
                return 0;
            }
            Run(opt);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 1;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("split-obb.exe - Divide un OBB de PVZ2 en partes para GitHub Releases");
        Console.WriteLine();
        Console.WriteLine("Uso:");
        Console.WriteLine("  split-obb.exe [-ObbPath ruta.obb] [-OutputDir carpeta] [-GitHubUser usuario]");
        Console.WriteLine("                [-GitHubRepo repo] [-Tag obb-502-v1] [-Version 1]");
        Console.WriteLine("                [-PartSize 1073741824] [-ManifestOnly] [-Force] [-Help]");
        Console.WriteLine();
        Console.WriteLine("Ejemplos:");
        Console.WriteLine("  split-obb.exe -GitHubUser Marlonleon2023");
        Console.WriteLine("  split-obb.exe -GitHubUser Marlonleon2023 -Tag obb-502-v2 -Version 2");
        Console.WriteLine("  split-obb.exe -ManifestOnly -GitHubUser Marlonleon2023");
        Console.WriteLine();
        Console.WriteLine("-PartSize admite bytes o sufijos KiB, MiB y GiB (por ejemplo 1GiB).");
        Console.WriteLine("Debe ser menor que 2 GiB (limite de assets de GitHub Releases).");
    }

    private static Options ParseArgs(string[] args)
    {
        Options opt = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string raw = args[i];
            string key = raw.ToLowerInvariant();
            if (key == "-help" || key == "--help" || key == "/?" || key == "-?")
            {
                opt.Help = true;
                continue;
            }
            if (key == "-manifestonly" || key == "--manifest-only" || key == "-manifest-only")
            {
                opt.ManifestOnly = true;
                continue;
            }
            if (key == "-force" || key == "--force")
            {
                opt.Force = true;
                continue;
            }

            if (key == "-obbpath" || key == "--obbpath" || key == "-obb" || key == "--obb")
            {
                opt.ObbPath = RequireValue(args, ref i, raw);
            }
            else if (key == "-outputdir" || key == "--outputdir" || key == "-out" || key == "--out")
            {
                opt.OutputDir = RequireValue(args, ref i, raw);
            }
            else if (key == "-githubuser" || key == "--github-user" || key == "-github-user")
            {
                opt.GitHubUser = RequireValue(args, ref i, raw);
            }
            else if (key == "-githubrepo" || key == "--github-repo" || key == "-github-repo")
            {
                opt.GitHubRepo = RequireValue(args, ref i, raw);
            }
            else if (key == "-tag" || key == "--tag")
            {
                opt.Tag = RequireValue(args, ref i, raw);
            }
            else if (key == "-version" || key == "--version")
            {
                int v;
                string val = RequireValue(args, ref i, raw);
                if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                {
                    throw new ArgumentException("Version invalida: " + val);
                }
                opt.Version = v;
            }
            else if (key == "-partsize" || key == "--part-size" || key == "-part-size")
            {
                opt.PartSize = ParsePartSize(RequireValue(args, ref i, raw));
            }
            else
            {
                throw new ArgumentException("Argumento no reconocido: " + raw + ". Usa -Help para ver las opciones.");
            }
        }
        return opt;
    }

    private static string RequireValue(string[] args, ref int index, string option)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException("Falta el valor para " + option);
        }
        index++;
        return args[index];
    }

    private static long ParsePartSize(string text)
    {
        string s = text.Trim();
        long multiplier = 1L;
        if (s.EndsWith("GiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L * 1024L * 1024L;
            s = s.Substring(0, s.Length - 3);
        }
        else if (s.EndsWith("MiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L * 1024L;
            s = s.Substring(0, s.Length - 3);
        }
        else if (s.EndsWith("KiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L;
            s = s.Substring(0, s.Length - 3);
        }

        long number;
        if (!long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            throw new ArgumentException("PartSize invalido: " + text + " (usa bytes o un valor como 1GiB)");
        }
        return checked(number * multiplier);
    }

    private static string GetPartName(int index, int digits)
    {
        return "obb.part" + index.ToString("D" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    private static string FormatByteSize(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L)
        {
            return (bytes / 1073741824.0).ToString("N2", CultureInfo.InvariantCulture) + " GiB";
        }
        if (bytes >= 1024L * 1024L)
        {
            return (bytes / 1048576.0).ToString("N2", CultureInfo.InvariantCulture) + " MiB";
        }
        return bytes.ToString("N0", CultureInfo.InvariantCulture) + " bytes";
    }

    private static string ComputeSha256Hex(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan))
        {
            byte[] buffer = new byte[BufferSize];
            int read;
            while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                sha.TransformBlock(buffer, 0, read, null, 0);
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            byte[] hash = sha.Hash;
            StringBuilder sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }

    private static string JsonEscape(string value)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
        return sb.ToString();
    }

    private static void Run(Options opt)
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string obbPath = opt.ObbPath;
        if (string.IsNullOrWhiteSpace(obbPath))
        {
            obbPath = Path.Combine(baseDir, "main.502.com.ea.game.pvz2_hex.obb");
        }
        obbPath = Path.GetFullPath(obbPath);
        if (!File.Exists(obbPath))
        {
            throw new FileNotFoundException("No se encontro el OBB: " + obbPath);
        }

        FileInfo obb = new FileInfo(obbPath);
        long total = obb.Length;
        if (total <= 0)
        {
            throw new InvalidOperationException("El OBB esta vacio: " + obb.FullName);
        }
        if (opt.PartSize <= 0 || opt.PartSize >= GitHubMaxAsset)
        {
            throw new ArgumentException("PartSize debe ser mayor que 0 y menor que 2 GiB (2147483648 bytes).");
        }
        if (opt.Version < 1)
        {
            throw new ArgumentException("Version debe ser 1 o mayor.");
        }

        string outputDir = opt.OutputDir;
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            outputDir = Path.Combine(Path.Combine(baseDir, "release"), opt.Tag);
        }
        string outFull = Path.GetFullPath(outputDir);
        string outRoot = Path.GetPathRoot(outFull);
        string outTrim = outFull.Length > outRoot.Length ? outFull.TrimEnd('\\', '/') : outFull;
        string obbDir = Path.GetDirectoryName(obb.FullName).TrimEnd('\\', '/');
        if (string.Equals(outTrim, obbDir, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("La carpeta de salida no puede ser la misma carpeta que contiene el OBB. Usa una subcarpeta (por ejemplo, release\\" + opt.Tag + ").");
        }

        int partCount = (int)Math.Ceiling(total / (double)opt.PartSize);
        int digits = Math.Max(3, partCount.ToString(CultureInfo.InvariantCulture).Length);

        if (opt.ManifestOnly)
        {
            if (!Directory.Exists(outFull))
            {
                throw new DirectoryNotFoundException("No existe la carpeta de salida para -ManifestOnly: " + outFull);
            }
        }
        else
        {
            if (!Directory.Exists(outFull))
            {
                Directory.CreateDirectory(outFull);
            }

            List<string> existingGenerated = new List<string>();
            foreach (string file in Directory.GetFiles(outFull))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("obb.part", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "hexius_obb.json", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    existingGenerated.Add(file);
                }
            }
            if (existingGenerated.Count > 0)
            {
                if (!opt.Force)
                {
                    throw new InvalidOperationException("La carpeta de salida ya contiene partes/manifiesto: " + outFull + ". Usa -Force para regenerarlos.");
                }
                for (int i = 0; i < existingGenerated.Count; i++)
                {
                    File.Delete(existingGenerated[i]);
                }
            }

            if (!string.IsNullOrEmpty(outRoot))
            {
                try
                {
                    DriveInfo drive = new DriveInfo(outRoot);
                    long needed = total + 67108864L;
                    if (drive.AvailableFreeSpace < needed)
                    {
                        throw new IOException(string.Format(CultureInfo.InvariantCulture,
                            "No hay espacio suficiente en {0}. Se necesitan {1}, disponibles {2}.",
                            outRoot, FormatByteSize(needed), FormatByteSize(drive.AvailableFreeSpace)));
                    }
                }
                catch (ArgumentException)
                {
                    // Ruta UNC o unidad sin DriveInfo: se omite la comprobacion.
                }
            }

            Console.WriteLine("OBB origen : " + obb.FullName);
            Console.WriteLine("Tamano      : " + total.ToString(CultureInfo.InvariantCulture) + " bytes (" + FormatByteSize(total) + ")");
            Console.WriteLine("Partes      : " + partCount.ToString(CultureInfo.InvariantCulture) + " x hasta " + FormatByteSize(opt.PartSize));
            Console.WriteLine("Salida      : " + outFull);
            Console.WriteLine();

            byte[] buffer = new byte[BufferSize];
            using (FileStream input = new FileStream(obb.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan))
            {
                for (int i = 1; i <= partCount; i++)
                {
                    string partName = GetPartName(i, digits);
                    string outPath = Path.Combine(outFull, partName);
                    long offset = (long)(i - 1) * opt.PartSize;
                    long expectedSize = Math.Min(opt.PartSize, total - offset);

                    Console.WriteLine("Copiando parte " + i.ToString(CultureInfo.InvariantCulture) + "/" + partCount.ToString(CultureInfo.InvariantCulture) + ": " + partName + " (" + FormatByteSize(expectedSize) + ")...");

                    long written = 0;
                    using (FileStream output = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
                    {
                        while (written < expectedSize)
                        {
                            long remaining = expectedSize - written;
                            int toRead = (int)Math.Min((long)buffer.Length, remaining);
                            int read = input.Read(buffer, 0, toRead);
                            if (read <= 0)
                            {
                                throw new EndOfStreamException("Fin de archivo inesperado al copiar " + partName + ".");
                            }
                            output.Write(buffer, 0, read);
                            written += read;
                        }
                        output.Flush(true);
                    }
                }
            }
            Console.WriteLine();
        }

        Console.WriteLine("Calculando SHA-256 del OBB completo...");
        string fullHash = ComputeSha256Hex(obb.FullName);

        List<PartInfo> parts = new List<PartInfo>();
        StringBuilder sums = new StringBuilder();
        sums.Append(fullHash).Append("  ").Append(obb.Name).Append('\n');

        for (int i = 1; i <= partCount; i++)
        {
            string partName = GetPartName(i, digits);
            string outPath = Path.Combine(outFull, partName);
            if (!File.Exists(outPath))
            {
                throw new FileNotFoundException("Falta la parte " + partName + " en " + outFull);
            }
            long offset = (long)(i - 1) * opt.PartSize;
            long expectedSize = Math.Min(opt.PartSize, total - offset);
            long actualSize = new FileInfo(outPath).Length;
            if (actualSize != expectedSize)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "La parte {0} tiene {1} bytes y se esperaban {2}. Vuelve a generar las partes con -Force.",
                    partName, actualSize, expectedSize));
            }

            Console.WriteLine("Hash parte " + i.ToString(CultureInfo.InvariantCulture) + "/" + partCount.ToString(CultureInfo.InvariantCulture) + ": " + partName);
            string hash = ComputeSha256Hex(outPath);
            PartInfo part = new PartInfo();
            part.Name = partName;
            part.Size = expectedSize;
            part.Sha256 = hash;
            parts.Add(part);
            sums.Append(hash).Append("  ").Append(partName).Append('\n');
        }

        StringBuilder json = new StringBuilder();
        json.Append("{\n");
        json.Append("  \"version\": ").Append(opt.Version.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        json.Append("  \"fileName\": \"").Append(JsonEscape(obb.Name)).Append("\",\n");
        json.Append("  \"size\": ").Append(total.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        json.Append("  \"sha256\": \"").Append(fullHash).Append("\",\n");
        json.Append("  \"parts\": [\n");
        for (int i = 0; i < parts.Count; i++)
        {
            PartInfo part = parts[i];
            string url = "https://github.com/" + opt.GitHubUser + "/" + opt.GitHubRepo + "/releases/download/" + opt.Tag + "/" + part.Name;
            json.Append("    {\n");
            json.Append("      \"name\": \"").Append(JsonEscape(part.Name)).Append("\",\n");
            json.Append("      \"url\": \"").Append(JsonEscape(url)).Append("\",\n");
            json.Append("      \"size\": ").Append(part.Size.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("      \"sha256\": \"").Append(part.Sha256).Append("\"\n");
            json.Append("    }");
            if (i + 1 < parts.Count)
            {
                json.Append(",");
            }
            json.Append("\n");
        }
        json.Append("  ]\n");
        json.Append("}\n");

        UTF8Encoding utf8NoBom = new UTF8Encoding(false);
        string manifestPath = Path.Combine(outFull, "hexius_obb.json");
        string sumsPath = Path.Combine(outFull, "SHA256SUMS.txt");
        File.WriteAllText(manifestPath, json.ToString(), utf8NoBom);
        File.WriteAllText(sumsPath, sums.ToString(), utf8NoBom);

        Console.WriteLine();
        Console.WriteLine("Listo.");
        Console.WriteLine("Manifiesto : " + manifestPath);
        Console.WriteLine("SHA-256 OBB: " + fullHash);
        Console.WriteLine("Sumas      : " + sumsPath);
        Console.WriteLine();
        if (string.Equals(opt.GitHubUser, "TU_USUARIO", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("ADVERTENCIA: Las URLs del manifiesto usan TU_USUARIO. Ejecuta de nuevo con -GitHubUser TU_USUARIO_REAL -ManifestOnly (y el mismo -Tag/-Version/-GitHubRepo) para poner tu usuario real.");
        }
        Console.WriteLine("Siguiente paso: crea el release '" + opt.Tag + "' en https://github.com/" + opt.GitHubUser + "/" + opt.GitHubRepo + "/releases/new");
        Console.WriteLine("y sube como assets el manifiesto y estas partes:");
        for (int i = 1; i <= partCount; i++)
        {
            Console.WriteLine("  - " + GetPartName(i, digits));
        }
        Console.WriteLine("  - hexius_obb.json");
    }
}
