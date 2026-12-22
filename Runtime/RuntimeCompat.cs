using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
#if SPT_5_0_IL2CPP
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#endif

namespace SearchBarExtended
{
	internal sealed class GameMember
	{
		private readonly FieldInfo _field;
		private readonly PropertyInfo _property;

		private GameMember(FieldInfo field, PropertyInfo property)
		{
			_field = field;
			_property = property;
		}

		internal static GameMember Find(Type type, string name)
		{
			if (string.IsNullOrEmpty(name)) return null;
			// Optional probes should not emit Harmony warnings for every missing candidate.
			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
				BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
			for (; type != null; type = type.BaseType)
			{
				FieldInfo field = type.GetField(name, flags);
				if (field != null) return new GameMember(field, null);
				PropertyInfo property = type.GetProperty(name, flags);
				if (property != null) return new GameMember(null, property);
			}
			return null;
		}

		internal object GetValue(object instance)
		{
			if (_field != null) return _field.GetValue(instance);
			if (_property != null) return _property.GetValue(instance, null);
			return null;
		}

		internal void SetValue(object instance, object value)
		{
			if (_field != null) _field.SetValue(instance, value);
			else if (_property != null) _property.SetValue(instance, value, null);
		}
	}

	internal static class RuntimeCompat
	{
		// IL2CPP can return a base wrapper even when the native object is a subclass.
		internal static T As<T>(UnityEngine.Object value) where T : UnityEngine.Object
		{
#if SPT_5_0_IL2CPP
			return value as T ?? value?.TryCast<T>();
#else
			return value as T;
#endif
		}

		internal static bool SameObject(object first, object second)
		{
#if SPT_5_0_IL2CPP
			if (first is IIl2CppObjectBase left && second is IIl2CppObjectBase right)
			{
				return left.Pointer == right.Pointer;
			}
#endif
			return ReferenceEquals(first, second);
		}

		internal static GameObject CreateGameObject(string name, params Type[] components)
		{
#if SPT_5_0_IL2CPP
			Il2CppReferenceArray<Il2CppSystem.Type> types = new Il2CppReferenceArray<Il2CppSystem.Type>(components.Length);
			for (int i = 0; i < components.Length; i++)
			{
				types[i] = Il2CppType.From(components[i]);
			}
			return new GameObject(name, types);
#else
			return new GameObject(name, components);
#endif
		}

		internal static UnityAction<T> CreateUnityAction<T>(Action<T> callback)
		{
#if SPT_5_0_IL2CPP
			return DelegateSupport.ConvertDelegate<UnityAction<T>>(callback);
#else
			return callback.Invoke;
#endif
		}
	}
}
