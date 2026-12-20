using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.LookupInUpdateAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class LookupInUpdateAnalyzerTests
{
    private const string UnityStub = """
        namespace UnityEngine
        {
            public class Object
            {
                public static T FindObjectOfType<T>() where T : Object => null;
            }
            public class Component : Object
            {
                public GameObject gameObject => null;
                public Transform transform => null;
                public T GetComponent<T>() => default;
            }
            public class GameObject : Object
            {
                public static GameObject Find(string name) => null;
                public T GetComponent<T>() => default;
            }
            public class Transform : Component { }
            public class Behaviour : Component { }
            public class MonoBehaviour : Behaviour { }
            public class Rigidbody : Component { }
            public class Collider : Component { }
            public class Camera : Behaviour { public static Camera main => null; }
        }
        """;

    [Fact]
    public Task Reports_lookups_every_frame() => V.VerifyAsync(UnityStub + """

        namespace Game
        {
            using UnityEngine;
            class GameManager : MonoBehaviour { }
            class Player : MonoBehaviour
            {
                void Update()
                {
                    var body = {|UNITY004:GetComponent<Rigidbody>()|};
                    var body2 = {|UNITY004:gameObject.GetComponent<Rigidbody>()|};
                    var body3 = {|UNITY004:this.transform.GetComponent<Rigidbody>()|};
                    var enemy = {|UNITY004:GameObject.Find("Enemy")|};
                    var manager = {|UNITY004:FindObjectOfType<GameManager>()|};
                    var cam = {|UNITY004:Camera.main|};
                }
                void FixedUpdate() { var c = {|UNITY004:Camera.main|}; }
            }
        }
        """);

    [Fact]
    public Task Ignores_setup_other_objects_and_non_behaviours() => V.VerifyAsync(UnityStub + """

        namespace Game
        {
            using UnityEngine;
            class Player : MonoBehaviour
            {
                Rigidbody body;
                Camera cam;
                void Awake() { body = GetComponent<Rigidbody>(); cam = Camera.main; }
                void Update(Collider hit) { }
                void Update() { var other = hit.GetComponent<Rigidbody>(); }
                Collider hit;
            }
            class NotABehaviour
            {
                void Update() { var c = Camera.main; var g = GameObject.Find("x"); }
            }
        }
        """);

    [Fact]
    public Task Ignores_projects_without_Unity() => V.VerifyAsync("""
        class Player
        {
            void Update() { }
        }
        """);
}
