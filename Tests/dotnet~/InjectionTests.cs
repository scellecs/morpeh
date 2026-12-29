using Scellecs.Morpeh;
using Xunit.Abstractions;

[assembly: GenericInjectionResolver(typeof(Tests.AssemblyGenericBox<>), typeof(Tests.AssemblyGenericBoxResolver))]
[assembly: GenericInjectionResolver(typeof(Tests.OverriddenGenericBox<>), typeof(Tests.AssemblyOverriddenBoxResolver))]

namespace Tests;

[Collection("Sequential")]
public class InjectionTests {
    private readonly ITestOutputHelper output;
    private readonly InjectionTable    injectionTable;
    
    public InjectionTests(ITestOutputHelper output) {
        this.output = output;
        MLogger.SetInstance(new XUnitLogger(this.output));
        
        this.injectionTable = new InjectionTable();
        this.injectionTable.Register(new BasicDisposableClass(), typeof(IDisposable));
    }

    [Fact]
    public void Get_ExistingResolves() {
        var instance = this.injectionTable.Get(typeof(IDisposable));
        Assert.NotNull(instance);
    }
    
    [Fact]
    public void Get_NonExistingThrows() {
        Assert.Throws<InvalidOperationException>(() => this.injectionTable.Get(typeof(BasicDisposableClass)));
    }
    
    [Fact]
    public void Register_ExistingThrows() {
        Assert.Throws<InvalidOperationException>(() => this.injectionTable.Register(new BasicDisposableClass(), typeof(IDisposable)));
    }
    
    [Fact]
    public void Register_NonExistingRegisters() {
        this.injectionTable.Register(new BasicDisposableClass());
        var instance = this.injectionTable.Get(typeof(BasicDisposableClass));
        Assert.NotNull(instance);
    }

    [Fact]
    public void Register_TwiceThrows() {
        Assert.Throws<InvalidOperationException>(() => this.injectionTable.Register(new BasicDisposableClass(), typeof(IDisposable)));
    }

    [Fact]
    public void UnRegister_ExistingUnregisters() {
        this.injectionTable.UnRegister(typeof(IDisposable));
        Assert.Throws<InvalidOperationException>(() => this.injectionTable.Get(typeof(IDisposable)));
    }
    
    [Fact]
    public void UnRegister_NonExistingIsSilent() {
        this.injectionTable.UnRegister(typeof(BasicDisposableClass));
    }

    [Fact]
    public void MultipleFields_InjectsCorrectly() => this.injectionTable.New<MultipleFieldsBaseClass>().Validate();
    
    [Fact]
    public void ParentClass_InjectsIncludingChildrenFields() => this.injectionTable.New<ParentClass>().Validate();

    [Fact]
    public void InjectableNonMiddlewareClass_InjectsIncludingChildrenFields() => this.injectionTable.New<NonInjectableMiddlewareClass>().Validate();

    [Fact]
    public void InjectableMiddlewareClass_InjectsIncludingChildrenFields() => this.injectionTable.New<InjectableMiddlewareClass>().Validate();

    [Fact]
    public void AssemblyGenericResolver_InjectsClosedGeneric() {
        this.injectionTable.Register(new AssemblyGenericBoxResolver());
        this.injectionTable.Register(new LocalOverriddenBoxResolver());

        var target = this.injectionTable.New<GenericResolverConsumer>();
        target.Validate();
    }

    [Fact]
    public void Scoped_RegistersLocally_AndFallsBackToParent() {
        var parentDisposable = this.injectionTable.Get<IDisposable>();
        var added = new BasicDisposableClass();

        var scoped = this.injectionTable.Scoped();
        scoped.Register(added);

        Assert.Same(scoped, scoped.Get<InjectionTable>());
        Assert.Same(added, scoped.Get<BasicDisposableClass>());
        Assert.Same(parentDisposable, scoped.Get<IDisposable>());
        Assert.True(scoped.TryGet<IDisposable>(out var tryParent));
        Assert.Same(parentDisposable, tryParent);
        Assert.Throws<InvalidOperationException>(() => this.injectionTable.Get<BasicDisposableClass>());
    }

    [Fact]
    public void Scoped_ShadowsParent_WithoutMutatingParent() {
        var original = this.injectionTable.Get<IDisposable>();
        var replacement = new BasicDisposableClass();

        var scoped = this.injectionTable.Scoped();
        scoped.Register(replacement, typeof(IDisposable));

        Assert.Same(replacement, scoped.Get<IDisposable>());
        Assert.Same(original, this.injectionTable.Get<IDisposable>());
        Assert.Throws<InvalidOperationException>(() => scoped.Register(new BasicDisposableClass(), typeof(IDisposable)));

        scoped.UnRegister(typeof(IDisposable));
        Assert.Same(original, scoped.Get<IDisposable>());
    }

    [Fact]
    public void Scoped_MultipleConcurrentAndNestedScopes_AreIndependent() {
        var original = this.injectionTable.Get<IDisposable>();
        var first = new BasicDisposableClass();
        var second = new BasicDisposableClass();
        var nested = new BasicDisposableClass();

        var scope1 = this.injectionTable.Scoped();
        var scope2 = this.injectionTable.Scoped();

        scope1.Register(first, typeof(IDisposable));
        scope2.Register(second, typeof(IDisposable));
        scope1.Register(first);

        var scope1Nested = scope1.Scoped();
        scope1Nested.Register(nested, typeof(IDisposable));

        Assert.Same(original, this.injectionTable.Get<IDisposable>());
        Assert.Same(first, scope1.Get<IDisposable>());
        Assert.Same(first, scope1.Get<BasicDisposableClass>());
        Assert.Same(second, scope2.Get<IDisposable>());
        Assert.False(scope2.TryGet<BasicDisposableClass>(out _));
        Assert.Same(nested, scope1Nested.Get<IDisposable>());
        Assert.Same(first, scope1Nested.Get<BasicDisposableClass>());
    }
}

public class BasicDisposableClass : IDisposable {
    public void Dispose() {
    }
}

[Injectable]
public partial class MultipleFieldsBaseClass {
    [Injectable]
    private IDisposable disposable1;

    [Injectable]
    private IDisposable disposable2 { get; set; }

    public virtual void Validate() {
        Assert.NotNull(this.disposable1);
        Assert.NotNull(this.disposable2);
    }
}

[Injectable]
public partial class ParentClass : MultipleFieldsBaseClass {
    [Injectable]
    private IDisposable disposable3;
    
    [Injectable]
    private IDisposable disposable4 { get; set; }
    
    public override void Validate() {
        base.Validate();
        
        Assert.NotNull(this.disposable3);
        Assert.NotNull(this.disposable4);
    }
}

public class NonInjectableMiddlewareClass : ParentClass {
    
}

[Injectable]
public partial class InjectableMiddlewareClass : NonInjectableMiddlewareClass {
    [Injectable]
    private IDisposable disposable5;
    
    [Injectable]
    private IDisposable disposable6 { get; set; }
    
    public override void Validate() {
        base.Validate();
        
        Assert.NotNull(this.disposable5);
        Assert.NotNull(this.disposable6);
    }
}

public class AssemblyGenericBox<T> {
    public string Source { get; init; } = string.Empty;
}

public class AssemblyGenericBoxResolver {
    public AssemblyGenericBox<T> Resolve<T>() => new AssemblyGenericBox<T> { Source = "assembly" };
}

public class OverriddenGenericBox<T> {
    public string Source { get; init; } = string.Empty;
}

public class AssemblyOverriddenBoxResolver {
    public OverriddenGenericBox<T> Resolve<T>() => new OverriddenGenericBox<T> { Source = "assembly" };
}

[GenericInjectionResolver(typeof(OverriddenGenericBox<>))]
public class LocalOverriddenBoxResolver {
    public OverriddenGenericBox<T> Resolve<T>() => new OverriddenGenericBox<T> { Source = "local" };
}

[Injectable]
public partial class GenericResolverConsumer {
    [Injectable]
    private AssemblyGenericBox<int> assemblyBox = null!;

    [Injectable]
    private OverriddenGenericBox<string> overriddenBox = null!;

    public void Validate() {
        Assert.NotNull(this.assemblyBox);
        Assert.Equal("assembly", this.assemblyBox.Source);
        Assert.NotNull(this.overriddenBox);
        Assert.Equal("local", this.overriddenBox.Source);
    }
}