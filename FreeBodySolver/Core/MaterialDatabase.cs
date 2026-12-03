using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using FreeBodySolver.Models;

namespace FreeBodySolver.Core
{
    public class VibrationSensor
    {
        public string Name { get; set; }
        public int NodeId { get; set; }
        public string Direction { get; set; } = "Y";
        public double X { get; set; }
        public double Y { get; set; }
    }

    public static class VibrationSensorDatabase
    {
        private static string filePath = "vibration_sensor_library.dat";

        public static List<VibrationSensor> Load()
        {
            var list = new List<VibrationSensor>();
            if (!System.IO.File.Exists(filePath)) return list;
            foreach (var line in System.IO.File.ReadAllLines(filePath))
            {
                var p = line.Split(';');
                if (p.Length < 5) continue;
                list.Add(new VibrationSensor
                {
                    Name = p[0],
                    NodeId = int.Parse(p[1], CultureInfo.InvariantCulture),
                    Direction = p[2],
                    X = double.Parse(p[3], CultureInfo.InvariantCulture),
                    Y = double.Parse(p[4], CultureInfo.InvariantCulture)
                });
            }
            return list;
        }

        private static void Write(List<VibrationSensor> list)
        {
            System.IO.File.WriteAllLines(filePath, list.Select(s => string.Join(";", s.Name, s.NodeId.ToString(CultureInfo.InvariantCulture), s.Direction, s.X.ToString(CultureInfo.InvariantCulture), s.Y.ToString(CultureInfo.InvariantCulture))));
        }

        public static void Save(VibrationSensor vs)
        {
            var list = Load();
            list.RemoveAll(s => s.Name.Equals(vs.Name, System.StringComparison.OrdinalIgnoreCase));
            list.Add(vs);
            Write(list);
        }

        public static void Delete(string name)
        {
            var list = Load();
            list.RemoveAll(s => s.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase));
            Write(list);
        }
    }

    public static class MaterialDatabase
    {
        private static string filePath = "material_library.dat";

        private static List<MaterialProfile> cachedMaterials;
        private static System.DateTime cachedStamp;

        public static List<MaterialProfile> LoadMaterials()
        {
            if (cachedMaterials != null && System.IO.File.Exists(filePath) && System.IO.File.GetLastWriteTimeUtc(filePath) == cachedStamp)
                return new List<MaterialProfile>(cachedMaterials);
            var res = LoadMaterialsUncached();
            if (System.IO.File.Exists(filePath)) { cachedStamp = System.IO.File.GetLastWriteTimeUtc(filePath); cachedMaterials = res; }
            return new List<MaterialProfile>(res);
        }

        private static List<MaterialProfile> LoadMaterialsUncached()
        {
            var list = new List<MaterialProfile>();

            if (!System.IO.File.Exists(filePath))
            {
                // Veritabanı yoksa varsayılan S280 oluşturulur
                var defaultMat = new MaterialProfile { Name = "S280", Fy = 280.0, Fu = 360.0 };
                list.Add(defaultMat);

                // STACKOVERFLOW ÇÖZÜMÜ: SaveMaterial çağırıp sonsuz döngüye girmek yerine 
                // ilk dosyayı doğrudan burada tek seferlik oluşturuyoruz.
                var initialLines = new List<string> { $"{defaultMat.Name};{defaultMat.Fy.ToString(CultureInfo.InvariantCulture)};{defaultMat.Fu.ToString(CultureInfo.InvariantCulture)}" };
                System.IO.File.WriteAllLines(filePath, initialLines);

                return list;
            }

            var lines = System.IO.File.ReadAllLines(filePath);
            foreach (var line in lines)
            {
                var parts = line.Split(';');
                if (parts.Length >= 3)
                {
                    list.Add(new MaterialProfile
                    {
                        Name = parts[0],
                        Fy = double.Parse(parts[1], CultureInfo.InvariantCulture),
                        Fu = double.Parse(parts[2], CultureInfo.InvariantCulture)
                    });
                }
            }
            return list;
        }

        public static void SaveMaterial(MaterialProfile mat)
        {
            var materials = LoadMaterials();
            materials.RemoveAll(m => m.Name.Equals(mat.Name, System.StringComparison.OrdinalIgnoreCase));
            materials.Add(mat);

            var lines = materials.Select(m => $"{m.Name};{m.Fy.ToString(CultureInfo.InvariantCulture)};{m.Fu.ToString(CultureInfo.InvariantCulture)}");
            System.IO.File.WriteAllLines(filePath, lines);
        }

        public static void DeleteMaterial(string name)
        {
            var materials = LoadMaterials();
            materials.RemoveAll(m => m.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase));

            var lines = materials.Select(m => $"{m.Name};{m.Fy.ToString(CultureInfo.InvariantCulture)};{m.Fu.ToString(CultureInfo.InvariantCulture)}");
            System.IO.File.WriteAllLines(filePath, lines);
        }
    }
}