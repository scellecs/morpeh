using System;
using System.Runtime.CompilerServices;

namespace Scellecs.Morpeh
{
    public static class EntityExtensionsObsoleteTag {
#if MORPEH_ENABLE_OBSOLETE_ENTITY_DATA_COMPONENT_API
        [Obsolete("[MORPEH] Will be removed in future versions, use TagStash.Add() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddComponent<T>(this Entity entity) where T : struct, ITagComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            entity.GetWorld().GetTagStash<T>().Add(entity);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use TagStash.Set() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddComponent<T>(this Entity entity, out bool exist) where T : struct, ITagComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            var stash = entity.GetWorld().GetTagStash<T>();
            exist = stash.Has(entity);
            if (!exist) {
                stash.Set(entity);
            }
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use TagStash.Set() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponent<T>(this Entity entity, in T value) where T : struct, ITagComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            entity.GetWorld().GetTagStash<T>().Set(entity);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use TagStash.Remove() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool RemoveComponent<T>(this Entity entity) where T : struct, ITagComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidRemoveOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return entity.GetWorld().GetTagStash<T>().Remove(entity);
        }

        [Obsolete("[MORPEH] Will be removed in future versions, use TagStash.Has() instead.")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Has<T>(this Entity entity) where T : struct, ITagComponent {
#if MORPEH_DEBUG
            if (entity.IsNullOrDisposed()) {
                InvalidHasOperationException.ThrowDisposedEntity(entity, typeof(T));
            }
#endif
            return entity.GetWorld().GetTagStash<T>().Has(entity);
        }
#endif
    }
}