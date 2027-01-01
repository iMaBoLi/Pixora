using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Pixora.Core
{
    internal static class JsonStore
    {
        public static T Load<T>(string path) where T : class, new()
        {
            try
            {
                if (!File.Exists(path)) return new T();
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8)) ?? new T();
            }
            catch (Exception error)
            {
                Log.Error("load " + Path.GetFileName(path), error);
                return new T();
            }
        }

        public static void Save<T>(string path, T value)
        {
            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var temp = path + ".tmp";
                File.WriteAllText(temp, serializer.Serialize(value), Encoding.UTF8);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception error)
            {
                Log.Error("save " + Path.GetFileName(path), error);
            }
        }
    }
}
