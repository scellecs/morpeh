using System.Runtime.InteropServices;
namespace Tests;

using Scellecs.Morpeh;

[EcsComponent]
public partial struct TagTest1 {
    
}

[EcsComponent]
public partial struct TagTest2 {
    
}

[EcsComponent]
public partial struct TagTest3 {
    
}

[EcsComponent]
public partial struct TagTest4 {
    
}

[EcsComponent]
public partial struct TagTest5 {
    
}

[EcsComponent]
public partial struct TagTest6 {
    
}

[EcsComponent]
public partial struct TagTest7 {
    
}

[EcsComponent]
public partial struct TagTest8 {
    
}

[EcsComponent(forceVariation: StashVariation.Data)]
public partial struct IntTest1 {
    public int value;
}

[EcsComponent(forceVariation: StashVariation.Data)]
public partial struct IntTest2 {
    public int value;
}

[EcsComponent(forceVariation: StashVariation.Data)]
public partial struct IntTest3 {
    public int value;
}

[EcsComponent(forceVariation: StashVariation.Data)]
public partial struct IntTest4 {
    public int value;
}

[EcsComponent]
public partial struct DisposableTest1 {
    public int    value;
    public Action<int> onDispose;
    
    public void Dispose() {
        this.onDispose?.Invoke(value);
    }
}

[EcsComponent]
public partial struct DisposableTest2 {
    public int         value;
    public Action<int> onDispose;
    
    public void Dispose() {
        this.onDispose?.Invoke(value);
    }
}

[EcsComponent]
public partial struct DisposableTest3 {
    public int         value;
    public Action<int> onDispose;
    
    public void Dispose() {
        this.onDispose?.Invoke(value);
    }
}

[EcsComponent]
public partial struct DisposableTest4 {
    public int         value;
    public Action<int> onDispose;
    
    public void Dispose() {
        this.onDispose?.Invoke(value);
    }
}

[EcsComponent]
public partial struct ManagedTest {
    public object value;
}

[EcsComponent]
public partial struct DisposableTest {
    public sealed class Handle {
        public bool value = true;
    }

    public Handle value;

    public void Dispose() {
        this.value.value = false;
    }
}

public class ActivableGameObject {
    public Action onActivate;
    public Action onDeactivate;

    public void Activate() {
        this.onActivate.Invoke();
    }

    public void Deactivate() {
        this.onDeactivate.Invoke();
    }
}

[EcsComponent]
public partial struct UnmanagedTest1 {
    public int value;
}

[EcsComponent]
public partial struct UnmanagedTest2 {
    public int value;
}

[EcsComponent]
public partial struct UnmanagedTest3 {
    public int value;
}

[EcsComponent]
public partial struct UnmanagedTest4 {
    public int value;
}

[EcsComponent]
public partial struct UnmanagedDisposableTest1 {
    public static Action<int>? onDispose;

    public int value;

    public void Dispose() {
        onDispose?.Invoke(this.value);
    }
}

[EcsComponent]
public partial struct UnmanagedDisposableTest2 {
    public int value;

    public void Dispose() {
    }
}

[EcsComponent]
public partial struct UnmanagedDisposableTest3 {
    public int value;

    public void Dispose() {
    }
}

[EcsComponent]
public partial struct UnmanagedDisposableTest4 {
    public int value;

    public void Dispose() {
    }
}

public struct DataAndUnmanagedTest : IDataComponent, IUnmanagedDataComponent {
    public int value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
[EcsComponent]
public partial struct PackedUnmanagedTest {
    public byte small;
    public long big;
    public double real;
}

[StructLayout(LayoutKind.Explicit, Size = 12)]
[EcsComponent]
public partial struct ExplicitUnmanagedTest {
    [FieldOffset(0)]
    public int number;

    [FieldOffset(0)]
    public float real;

    [FieldOffset(5)]
    public ushort shifted;
}

public struct DataAndDisposableTest : IDataComponent, IDisposableComponent {
    public int value;

    public void Dispose() {
    }
}

public struct PooledObjectView : IDisposableComponent {
    public ActivableGameObject go;

    public void Dispose() {
        this.go?.Deactivate();
    }
}