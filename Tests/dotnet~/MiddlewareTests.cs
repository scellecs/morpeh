using System;
using System.Collections.Generic;
using Scellecs.Morpeh;
using Xunit.Abstractions;

[assembly: EcsSystemUpdateMiddleware(typeof(Tests.AssemblySystemMiddleware), 10)]
[assembly: EcsSystemsGroupUpdateMiddleware(typeof(Tests.AssemblyGroupMiddleware), 10)]

namespace Tests;

[Collection("Sequential")]
public class MiddlewareTests {
    private readonly ITestOutputHelper output;

    public MiddlewareTests(ITestOutputHelper output) {
        this.output = output;
        MLogger.SetInstance(new XUnitLogger(this.output));
    }

    [Fact]
    public void AssemblyAndLocalMiddlewares_RunInPriorityOrder_AndDispose() {
        MiddlewareLog.Events.Clear();

        using var world = World.Create();
        var group = new MiddlewareTestGroup(world);

        group.CallUpdate(0.016f);
        group.CallDispose();

        Assert.Equal(
            new[] {
                "grp-local:begin:MiddlewareTestGroup",
                "grp-asm:begin:MiddlewareTestGroup",
                "sys-local:begin:MiddlewareTestSystem",
                "sys-asm:begin:MiddlewareTestSystem",
                "sys:update",
                "sys-asm:end:MiddlewareTestSystem",
                "sys-local:end:MiddlewareTestSystem",
                "grp-asm:end:MiddlewareTestGroup",
                "grp-local:end:MiddlewareTestGroup",
                "sys-asm:dispose:MiddlewareTestSystem",
                "grp-asm:dispose:MiddlewareTestGroup",
            },
            MiddlewareLog.Events);
    }
}

internal static class MiddlewareLog {
    public static readonly List<string> Events = new List<string>();
}

public readonly struct AssemblySystemMiddleware : IDisposable {
    private readonly string name;

    public AssemblySystemMiddleware(string systemName) {
        this.name = systemName;
    }

    public void Begin() => MiddlewareLog.Events.Add($"sys-asm:begin:{this.name}");
    public void End() => MiddlewareLog.Events.Add($"sys-asm:end:{this.name}");
    public void Dispose() => MiddlewareLog.Events.Add($"sys-asm:dispose:{this.name}");
}

[EcsSystemUpdateMiddleware(5)]
public readonly struct LocalSystemMiddleware {
    private readonly string name;

    public LocalSystemMiddleware(string systemName) {
        this.name = systemName;
    }

    public void Begin() => MiddlewareLog.Events.Add($"sys-local:begin:{this.name}");
    public void End() => MiddlewareLog.Events.Add($"sys-local:end:{this.name}");
}

public readonly struct AssemblyGroupMiddleware : IDisposable {
    private readonly string name;

    public AssemblyGroupMiddleware(string groupName) {
        this.name = groupName;
    }

    public void Begin() => MiddlewareLog.Events.Add($"grp-asm:begin:{this.name}");
    public void End() => MiddlewareLog.Events.Add($"grp-asm:end:{this.name}");
    public void Dispose() => MiddlewareLog.Events.Add($"grp-asm:dispose:{this.name}");
}

[EcsSystemsGroupUpdateMiddleware(5)]
public readonly struct LocalGroupMiddleware {
    private readonly string name;

    public LocalGroupMiddleware(string groupName) {
        this.name = groupName;
    }

    public void Begin() => MiddlewareLog.Events.Add($"grp-local:begin:{this.name}");
    public void End() => MiddlewareLog.Events.Add($"grp-local:end:{this.name}");
}

[EcsSystem(alwaysEnabled: true)]
public partial class MiddlewareTestSystem {
    public void OnUpdate(float deltaTime) {
        MiddlewareLog.Events.Add("sys:update");
    }
}

[EcsSystemsGroup]
public partial struct MiddlewareTestGroup {
    private MiddlewareTestSystem system;
}
