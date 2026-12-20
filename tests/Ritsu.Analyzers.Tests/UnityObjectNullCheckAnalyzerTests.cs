using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.UnityObjectNullCheckAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class UnityObjectNullCheckAnalyzerTests
{
    private const string UnityStub = """
        namespace UnityEngine
        {
            public class Object
            {
                public static bool operator ==(Object? a, Object? b) => ReferenceEquals(a, b);
                public static bool operator !=(Object? a, Object? b) => !ReferenceEquals(a, b);
                public override bool Equals(object? o) => ReferenceEquals(this, o);
                public override int GetHashCode() => 0;
                public static implicit operator bool(Object? o) => o != null;
            }
            public class Component : Object { public void Hit() { } }
            public class Rigidbody : Component { }
        }
        """;

    [Fact]
    public Task Reports_null_forms_that_skip_the_operator() => V.VerifyAsync(UnityStub + """

        #nullable enable
        class Enemy
        {
            UnityEngine.Rigidbody? body;
            UnityEngine.Component? target;

            void A(UnityEngine.Component? c, UnityEngine.Component fallback)
            {
                if ({|UNITY001:c is null|}) return;
                if ({|UNITY001:target is not null|}) { }
                {|UNITY001:target?.Hit()|};
                var t = {|UNITY001:target ?? fallback|};
                {|UNITY001:body ??= new UnityEngine.Rigidbody()|};
            }
        }
        """);

    [Fact]
    public Task Accepts_operator_checks_and_plain_objects() => V.VerifyAsync(UnityStub + """

        #nullable enable
        class Enemy
        {
            UnityEngine.Component? target;
            string? name;

            void A()
            {
                if (target == null) return;
                if (target != null) target.Hit();
                if (target) { }
                if (name is null) { }
                var n = name ?? "";
                var l = name?.Length;
            }
        }
        """);
}
