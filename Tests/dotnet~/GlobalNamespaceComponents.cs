// No "using Scellecs.Morpeh" here: the generated code must not depend on it.
[Scellecs.Morpeh.EcsComponent]
public partial struct GlobalNamespaceUnmanagedDisposable {
    public static int lastDisposed;

    public int value;

    public void Dispose() {
        lastDisposed = this.value;
    }
}
