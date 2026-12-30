using System;
using System.Runtime.CompilerServices;

namespace Scellecs.Morpeh
{
    public static class EntityExtensionsObsoleteUnmanaged {
#if MORPEH_ENABLE_OBSOLETE_ENTITY_DATA_COMPONENT_API
        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Add() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T AddComponent<T>(this Entity entity) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return ref entity.GetWorld().GetUnmanagedStash<T>().Add(entity);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Add() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T AddComponent<T>(this Entity entity, out bool exist) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return ref entity.GetWorld().GetUnmanagedStash<T>().Add(entity, out exist);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Get() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T GetComponent<T>(this Entity entity) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return ref entity.GetWorld().GetUnmanagedStash<T>().Get(entity);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Get() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T GetComponent<T>(this Entity entity, out bool exist) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return ref entity.GetWorld().GetUnmanagedStash<T>().Get(entity, out exist);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Set() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponent<T>(this Entity entity, in T value) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            entity.GetWorld().GetUnmanagedStash<T>().Set(entity, value);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Remove() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool RemoveComponent<T>(this Entity entity) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidRemoveOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return entity.GetWorld().GetUnmanagedStash<T>().Remove(entity);
        }
        
        [Obsolete("[MORPEH] Will be removed in future versions, use UnmanagedStash.Has() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Has<T>(this Entity entity) where T : unmanaged, IUnmanagedDataComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidHasOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return entity.GetWorld().GetUnmanagedStash<T>().Has(entity);
        }
#endif
    }
}