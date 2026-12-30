#if UNITY_EDITOR
namespace Scellecs.Morpeh.Tests.Unity {
    public struct TestComponent0 : IUnmanagedDataComponent {
        public int value;
    }

    public struct TestComponent1 : IUnmanagedDataComponent { 
        public int value; 
    }

    public struct TestDisposableComponent : IUnmanagedDisposableComponent {
        public int value;

        public void Dispose() {
        }
    }
}
#endif
