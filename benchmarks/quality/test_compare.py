import unittest

from compare import compare, confirmed


def sample(*findings, ms=100, size=100):
    return {"Lib": {"files": 1, "stats": {"Count": len(findings), "Ms": ms, "Bytes": size},
                    "findings": findings}}


class ComparisonTests(unittest.TestCase):
    labels = {"required": {"Lib/file.cs:1:1:A": "positive"},
              "quiet": {"Lib/file.cs:2:A": "negative"},
              "noise": {"Lib/file.cs:3:1:B": "intentional"}}

    def test_same_count_can_hide_both_a_miss_and_a_false_alarm(self):
        _, changes, errors, _ = compare(sample("Lib/file.cs:1:1:A"),
                                        sample("Lib/file.cs:2:5:A"), self.labels)
        self.assertEqual(2, len(changes))
        self.assertEqual(["Missing: Lib/file.cs:1:1:A", "Unexpected: Lib/file.cs:2:A"], errors)

    def test_cost_and_context_warnings_are_advisory(self):
        report, _, errors, warnings = compare(sample("Lib/file.cs:1:1:A"),
            sample("Lib/file.cs:1:1:A", "Lib/file.cs:3:1:B", ms=130, size=112), self.labels)
        self.assertIn("still present: 1/1", report)
        self.assertFalse(errors)
        self.assertEqual(2, len(warnings))

    def test_same_cost_and_findings(self):
        data = sample("Lib/file.cs:1:1:A")
        self.assertEqual(([], [], {}), compare(data, data, self.labels)[1:])

    def test_empty_report_fails(self):
        with self.assertRaises(ValueError):
            compare({}, {}, self.labels)

    def test_only_repeatable_regressions_are_reported(self):
        first = {"Lib Ms": 0.30, "Lib Bytes": 0.14}
        second = {"Lib Ms": 0.26, "Other Bytes": 0.18}
        self.assertEqual(["Lib Ms +30.0% / +26.0%"], confirmed(first, second))
