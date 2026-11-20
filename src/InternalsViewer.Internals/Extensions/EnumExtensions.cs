using System.ComponentModel;
using System.Reflection;

namespace InternalsViewer.Internals.Extensions;

public static class EnumExtensions
{
    public static string GetDescription<T>(this T value) where T : struct, Enum
        => Descriptions<T>.Values.TryGetValue(value, out var description) ? description : value.ToString();

    public static IEnumerable<string> GetFlagDescriptions<T>(this T value) where T : struct, Enum
        => Enum.GetValues<T>()
               .Where(f => !EqualityComparer<T>.Default.Equals(f, default) && value.HasFlag(f))
               .Select(f => f.GetDescription());

    private static class Descriptions<T> where T : struct, Enum
    {
        public static Dictionary<T, string> Values { get; } = Read();

        private static Dictionary<T, string> Read()
        {
            var values = new Dictionary<T, string>();

            foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                values.TryAdd((T)field.GetValue(null)!, field.GetCustomAttribute<DescriptionAttribute>()?.Description ?? field.Name);
            }

            return values;
        }
    }
}
