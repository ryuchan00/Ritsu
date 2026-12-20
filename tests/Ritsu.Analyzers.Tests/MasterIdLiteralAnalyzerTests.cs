using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.MasterIdLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class MasterIdLiteralAnalyzerTests
{
    [Fact]
    public Task Reports_ids_compared_with_numbers() => V.VerifyAsync("""
        class Item { public int ItemId; public int RoleId; public long reward_code; }
        class C
        {
            const int AdminRoleId = 3;
            string A(Item item, int stageId)
            {
                if ({|HC001:item.ItemId == 1001|}) return "sword";
                if ({|HC001:item.RoleId != AdminRoleId|}) return "user";
                if ({|HC001:2002 == item.ItemId|}) return "shield";
                if (item.ItemId is {|HC001:5|} or {|HC001:6|}) return "quest";
                switch (stageId)
                {
                    case {|HC001:10|}: return "boss";
                }
                return item.reward_code switch { {|HC001:200|} => "gold", _ => "" };
            }
        }
        """);

    [Fact]
    public Task Ignores_sentinels_enums_and_master_values() => V.VerifyAsync("""
        enum Kind { Weapon = 1 }
        class Item { public int ItemId; public Kind Kind; public int Count; }
        class Master { public int SwordId; }
        class C
        {
            bool A(Item item, Master master) =>
                item.ItemId == 0 || item.ItemId == -1 || item.Kind == Kind.Weapon ||
                item.ItemId == master.SwordId || item.Count == 3;

            bool B(int StatusCode, int exitCode, ulong userId, int legacyId) =>
                StatusCode == 404 || exitCode != 1 || userId == ulong.MaxValue || legacyId == 7;
        }
        """, editorConfig: "ritsu.hc001.excluded_names = legacyId");
}
