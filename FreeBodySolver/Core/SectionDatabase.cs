using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FreeBodySolver.Models;

namespace FreeBodySolver.Core
{
    public static class SectionDatabase
    {
        private static readonly string filePath = "sections.csv";

        public static string SectionCreatorFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sections");

        private static readonly List<string> ExternalFiles = LoadSavedExternalFiles();

        private static string ExternalListFile
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SectionCreator", "external_section_dbs.txt"); }
        }

        private static List<string> LoadSavedExternalFiles()
        {
            var list = new List<string>();
            try
            {
                if (File.Exists(ExternalListFile))
                    foreach (var f in File.ReadAllLines(ExternalListFile).Select(x => x.Trim()).Where(x => x.Length > 0 && File.Exists(x)))
                        if (!list.Contains(f, StringComparer.OrdinalIgnoreCase)) list.Add(f);
            }
            catch (Exception) { }
            return list;
        }

        public static void RegisterExternalFile(string dbFile)
        {
            if (string.IsNullOrWhiteSpace(dbFile) || ExternalFiles.Contains(dbFile, StringComparer.OrdinalIgnoreCase)) return;
            if (dbFile.StartsWith(SectionCreatorFolder, StringComparison.OrdinalIgnoreCase)) return;
            ExternalFiles.Add(dbFile);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ExternalListFile));
                File.WriteAllLines(ExternalListFile, ExternalFiles);
            }
            catch (Exception) { }
        }

        private static List<SectionProfile> cachedProfiles;
        private static string cachedSignature;

        private static string BuildSignature()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                if (File.Exists(filePath)) sb.Append(File.GetLastWriteTimeUtc(filePath).Ticks).Append('|');
                var files = GetDatabaseFiles().Concat(ExternalFiles.ToList());
                foreach (var f in files)
                    sb.Append(f).Append(':').Append(File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks : 0).Append('|');
            }
            catch (Exception) { }
            return sb.ToString();
        }

        public static List<SectionProfile> LoadProfiles()
        {
            string sig = BuildSignature();
            if (cachedProfiles == null || sig != cachedSignature)
            {
                cachedProfiles = LoadProfilesUncached();
                cachedSignature = sig;
            }
            return new List<SectionProfile>(cachedProfiles);
        }

        private static List<SectionProfile> LoadProfilesUncached()
        {
            var list = LoadCsv();
            foreach (var p in LoadSectionCreatorProfiles().Concat(LoadSectionCreatorProfiles(ExternalFiles.ToList())))
            {
                list.RemoveAll(x => x.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
                list.Add(p);
            }
            return list;
        }

        public static List<string> GetDatabaseFiles()
        {
            var result = new List<string>();
            try
            {
                if (Directory.Exists(SectionCreatorFolder))
                    result.AddRange(Directory.GetFiles(SectionCreatorFolder).Where(f => f.EndsWith(".arksec", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f));
            }
            catch (Exception) { }
            return result;
        }

        public static SectionCreator.Core.Storage.SectionRecord FindRecord(string name)
        {
            try
            {
                foreach (var file in GetDatabaseFiles().Concat(ExternalFiles.ToList()))
                {
                    var rec = SectionCreator.Core.Storage.SectionStore.Load(file).Find(name);
                    if (rec != null) return rec;
                }
            }
            catch (Exception) { }
            return null;
        }

        private static readonly Dictionary<string, Tuple<long, List<SectionProfile>>> fileCache = new Dictionary<string, Tuple<long, List<SectionProfile>>>(StringComparer.OrdinalIgnoreCase);

        public static List<SectionProfile> LoadProfilesFromFile(string dbFile)
        {
            RegisterExternalFile(dbFile);
            long ticks = File.Exists(dbFile) ? File.GetLastWriteTimeUtc(dbFile).Ticks : 0;
            Tuple<long, List<SectionProfile>> c;
            if (fileCache.TryGetValue(dbFile, out c) && c.Item1 == ticks) return new List<SectionProfile>(c.Item2);
            var list = LoadSectionCreatorProfiles(new[] { dbFile });
            fileCache[dbFile] = Tuple.Create(ticks, list);
            return new List<SectionProfile>(list);
        }

        private static List<SectionProfile> LoadSectionCreatorProfiles(IEnumerable<string> files = null)
        {
            var list = new List<SectionProfile>();
            try
            {
                if (files == null)
                {
                    if (!Directory.Exists(SectionCreatorFolder)) return list;
                    files = Directory.GetFiles(SectionCreatorFolder).Where(f => f.EndsWith(".arksec", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToArray();
                }
                foreach (var file in files)
                {
                    var store = SectionCreator.Core.Storage.SectionStore.Load(file);
                    foreach (var r in store.Records)
                    {
                        if (r == null || string.IsNullOrWhiteSpace(r.Name) || r.Gross == null || r.Gross.Area <= 0) continue;
                        var fsa = r.FsaSummary;
                        var axial = fsa?.AxialCompression0;
                        var bendY = fsa?.Bending0;
                        var bendZ = PickLower(fsa?.Bending90, fsa?.Bending270);
                        bool hasFsa = axial != null && bendY != null && bendZ != null;
                        list.Add(new SectionProfile
                        {
                            HasFsa = hasFsa,
                            P_crl_Len = LocalLen(axial), P_crd_Len = DistLen(axial),
                            MY_crl_Len = LocalLen(bendY), MY_crd_Len = DistLen(bendY),
                            MZ_crl_Len = LocalLen(bendZ), MZ_crd_Len = DistLen(bendZ),
                            M90_crl = LocalFactor(fsa?.Bending90), M90_crd = DistFactor(fsa?.Bending90),
                            M90_crl_Len = LocalLen(fsa?.Bending90), M90_crd_Len = DistLen(fsa?.Bending90),
                            M270_crl = LocalFactor(fsa?.Bending270), M270_crd = DistFactor(fsa?.Bending270),
                            M270_crl_Len = LocalLen(fsa?.Bending270), M270_crd_Len = DistLen(fsa?.Bending270),
                            P_crl = LocalFactor(axial), P_crd = DistFactor(axial),
                            M_Flange_crl = LocalFactor(bendY), M_Flange_crd = DistFactor(bendY),
                            M_Web_crl = LocalFactor(bendZ), M_Web_crd = DistFactor(bendZ), // tasarım: 90/270 içinden düşük olan
                            M_Lip_crl = LocalFactor(fsa?.Bending90), M_Lip_crd = DistFactor(fsa?.Bending90),
                            Name = r.Name,
                            ShapeType = r.Kind == "C" ? "Lipped C Shape" : "U Shape",
                            A = (float)r.WebHeight,
                            B = (float)r.FlangeWidth,
                            C = (float)r.LipLength,
                            R = (float)r.InnerRadius,
                            t = (float)r.Thickness,
                            IsDoubleProfile = r.DoubleSection,
                            MirrorOffset = (float)r.Gap,
                            GrossArea = r.Gross.Area,
                            GrossIx = r.Gross.Ix,
                            GrossIy = r.Gross.Iy,
                            GrossJ = r.Gross.J,
                            GrossSx = r.Gross.Sx,
                            GrossSy = r.Gross.Sy,
                            GrossCw = r.Gross.Cw,
                            GrossXo = r.Gross.Xo,
                            GrossYo = r.Gross.Yo,
                            GrossRo = r.Gross.Ro,
                            MaterialName = r.Material?.Name,
                            MaterialE = r.Material?.ElasticModulus ?? 0,
                            MaterialG = r.Material?.G ?? 0,
                            MaterialFy = r.Material?.YieldStress ?? 0,
                            MaterialFu = r.Material?.UltimateStress ?? 0,
                            MaterialDensity = r.Material?.Density ?? 0
                        });
                    }
                }
            }
            catch (Exception) { }
            return list;
        }

        private static SectionCreator.Core.Fsa.FsaModeSummary PickLower(SectionCreator.Core.Fsa.FsaModeSummary a, SectionCreator.Core.Fsa.FsaModeSummary b)
        {
            if (a == null) return b;
            if (b == null) return a;
            return Math.Min(a.MinimumLoadFactor, a.MinimumLoadFactor2) <= Math.Min(b.MinimumLoadFactor, b.MinimumLoadFactor2) ? a : b;
        }

        // Kısa yarım dalga boylu minimum yerel, uzun olan çarpık (distortional) burkulmadır.
        private static double LocalLen(SectionCreator.Core.Fsa.FsaModeSummary m)
        {
            return m == null ? 0.0 : Math.Min(m.CriticalLengthMm, m.CriticalLengthMm2);
        }

        private static double DistLen(SectionCreator.Core.Fsa.FsaModeSummary m)
        {
            return m == null ? 0.0 : Math.Max(m.CriticalLengthMm, m.CriticalLengthMm2);
        }

        private static double LocalFactor(SectionCreator.Core.Fsa.FsaModeSummary m)
        {
            if (m == null) return 1.0;
            return m.CriticalLengthMm <= m.CriticalLengthMm2 ? m.MinimumLoadFactor : m.MinimumLoadFactor2;
        }

        private static double DistFactor(SectionCreator.Core.Fsa.FsaModeSummary m)
        {
            if (m == null) return 1.0;
            return m.CriticalLengthMm <= m.CriticalLengthMm2 ? m.MinimumLoadFactor2 : m.MinimumLoadFactor;
        }

        private static List<SectionProfile> LoadCsv()
        {
            var list = new List<SectionProfile>();
            if (!File.Exists(filePath)) return list;

            try
            {
                var lines = File.ReadAllLines(filePath);
                foreach (var l in lines)
                {
                    if (string.IsNullOrWhiteSpace(l)) continue;
                    var parts = l.Split(';');
                    if (parts.Length >= 9) // Eski formatta en az 9 parça vardı
                    {
                        var profile = new SectionProfile
                        {
                            Name = parts[0],
                            ShapeType = parts[1],
                            A = float.TryParse(parts[2].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float a) ? a : 0f,
                            B = float.TryParse(parts[3].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float b) ? b : 0f,
                            C = float.TryParse(parts[4].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float c) ? c : 0f,
                            R = float.TryParse(parts[5].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float r) ? r : 0f,
                            t = float.TryParse(parts[6].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float t) ? t : 0f,
                            IsDoubleProfile = bool.TryParse(parts[7], out bool isDouble) ? isDouble : false,
                            MirrorOffset = float.TryParse(parts[8].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float mo) ? mo : 0f,

                            // YENİ EKLENEN CRL VE CRD PARAMETRELERİ (GÜVENLİ OKUMA)
                            P_crl = parts.Length > 9 && double.TryParse(parts[9].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p9) ? p9 : 1.0,
                            P_crd = parts.Length > 10 && double.TryParse(parts[10].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p10) ? p10 : 1.0,
                            M_Flange_crl = parts.Length > 11 && double.TryParse(parts[11].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p11) ? p11 : 1.0,
                            M_Flange_crd = parts.Length > 12 && double.TryParse(parts[12].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p12) ? p12 : 1.0,
                            M_Web_crl = parts.Length > 13 && double.TryParse(parts[13].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p13) ? p13 : 1.0,
                            M_Web_crd = parts.Length > 14 && double.TryParse(parts[14].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p14) ? p14 : 1.0,
                            M_Lip_crl = parts.Length > 15 && double.TryParse(parts[15].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p15) ? p15 : 1.0,
                            M_Lip_crd = parts.Length > 16 && double.TryParse(parts[16].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double p16) ? p16 : 1.0
                        };
                        list.Add(profile);
                    }
                }
            }
            catch (Exception)
            {
                // Dosya okuma sırasında beklenmedik bir hata olursa listenin o ana kadar okunabilen kısmını döndürür
            }

            return list;
        }

        public static void SaveProfile(SectionProfile profile)
        {
            var list = LoadProfiles();
            list.RemoveAll(x => x.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
            list.Add(profile);
            WriteToFile(list);
        }

        public static void DeleteProfile(string name)
        {
            var list = LoadProfiles();
            list.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            WriteToFile(list);
        }

        private static void WriteToFile(List<SectionProfile> profiles)
        {
            using (StreamWriter sw = new StreamWriter(filePath))
            {
                foreach (var profile in profiles)
                {
                    // TAMAMLANMIŞ KAYIT SATIRI
                    string line = $"{profile.Name};{profile.ShapeType};{profile.A.ToString(CultureInfo.InvariantCulture)};{profile.B.ToString(CultureInfo.InvariantCulture)};{profile.C.ToString(CultureInfo.InvariantCulture)};{profile.R.ToString(CultureInfo.InvariantCulture)};{profile.t.ToString(CultureInfo.InvariantCulture)};{profile.IsDoubleProfile};{profile.MirrorOffset.ToString(CultureInfo.InvariantCulture)};{profile.P_crl.ToString(CultureInfo.InvariantCulture)};{profile.P_crd.ToString(CultureInfo.InvariantCulture)};{profile.M_Flange_crl.ToString(CultureInfo.InvariantCulture)};{profile.M_Flange_crd.ToString(CultureInfo.InvariantCulture)};{profile.M_Web_crl.ToString(CultureInfo.InvariantCulture)};{profile.M_Web_crd.ToString(CultureInfo.InvariantCulture)};{profile.M_Lip_crl.ToString(CultureInfo.InvariantCulture)};{profile.M_Lip_crd.ToString(CultureInfo.InvariantCulture)}";
                    sw.WriteLine(line);
                }
            }
        }
    }
}