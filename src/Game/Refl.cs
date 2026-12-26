#if YX_GAME
using System;
using System.Collections.Generic;
using System.Reflection;

namespace YxRankDream.Game
{
    internal static class Refl
    {
        static readonly Dictionary<string, FieldInfo> Fields = new Dictionary<string, FieldInfo>();

        static FieldInfo Field(object instance, string name)
        {
            Type type = instance.GetType();
            string key = type.FullName + "." + name;
            FieldInfo field;
            if (!Fields.TryGetValue(key, out field))
            {
                field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null) throw new MissingFieldException(key);
                Fields[key] = field;
            }
            return field;
        }

        public static object Get(object instance, string name)
        {
            return Field(instance, name).GetValue(instance);
        }

        public static void Set(object instance, string name, object value)
        {
            Field(instance, name).SetValue(instance, value);
        }

        public static void CallView(object view, string name, params object[] args)
        {
            // The SDK reference set omits the scroll view's FancyScrollView base assembly.
            MethodInfo method = view.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (method == null) throw new MissingMethodException(name);
            method.Invoke(view, args);
        }
    }
}
#endif
