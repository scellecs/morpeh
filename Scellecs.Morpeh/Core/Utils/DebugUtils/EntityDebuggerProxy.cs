#if UNITY_EDITOR || DEBUG && !ENABLE_MONO && !ENABLE_IL2CPP
using System;
using System.Collections.Generic;
using System.Diagnostics;
namespace Scellecs.Morpeh {
    public sealed class EntityDebuggerProxy {
        private readonly Entity entity;

        public EntityDebuggerProxy(Entity entity) {
            this.entity = entity;
        }

        [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
        public IComponent[] Components => GetComponents();

        private IComponent[] GetComponents() {
            var world = this.entity.GetWorld();
            if (world != null && !world.IsDisposed(this.entity)) {
                var entityData = world.entities[this.entity.Id];
                var archetype = entityData.currentArchetype;
                var dirtySlot = entityData.dirtySlot;
                var addedCount = 0;
                var removedCount = 0;
                int[] addedComponents = null;
                int addedOffset = 0;
                int[] removedComponents = null;
                int removedOffset = 0;
                if (dirtySlot > 0) {
                    var slot = dirtySlot - 1;
                    var buf = world.dirtyBuffer;
                    addedCount = buf.addedCounts[slot];
                    removedCount = buf.removedCounts[slot];
                    if (addedCount > 0) {
                        addedComponents = buf.GetAddedBuffer(slot, addedCount, out addedOffset);
                    }
                    if (removedCount > 0) {
                        removedComponents = buf.GetRemovedBuffer(slot, removedCount, out removedOffset);
                    }
                }
                Span<int> typeIds = stackalloc int[addedCount + (archetype != null ? archetype.components.length : 0)];
                var counter = 0;
                for (int i = 0; i < addedCount; i++) {
                    typeIds[counter++] = addedComponents[addedOffset + i];
                }

                if (archetype != null) {
                    var componentIds = archetype.components;
                    foreach (var typeId in componentIds) {
                        var isRemoved = false;
                        for (int i = 0; i < removedCount; i++) {
                            if (removedComponents[removedOffset + i] == typeId) {
                                isRemoved = true;
                                break;
                            }
                        }

                        if (!isRemoved) {
                            typeIds[counter++] = typeId;
                        }
                    }
                }

                if (counter > 0) {
                    var components = new IComponent[counter];
                    for (int i = 0; i < counter; i++) {
                        var typeId = typeIds[i];
                        if (ComponentId.TryGet(typeId, out var type))
                        {
                            components[i] = world.GetBoxed(type, this.entity);
                        }
                    }

                    return components;
                }
            }

            return default;
        }
    }
}
#endif