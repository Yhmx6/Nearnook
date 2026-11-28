import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from recall import search


class KeywordBaseline(unittest.TestCase):
    rows = [
        {"Mine": True, "Text": "记住：饮品=拿铁", "When": "/Date(1700000000000)/"},
        {"Mine": True, "Text": "记住：饮品=乌龙茶", "When": "/Date(1700000059000+0800)/",
         "PreferenceKey": "饮品", "PreferenceValue": "乌龙茶"},
        {"Mine": False, "Text": "我喜欢雨天", "When": "/Date(1700000060000)/",
         "PreferenceKey": "天气", "PreferenceValue": "雨天"},
    ]

    def test_offline_query_returns_current_fact_and_original_message(self):
        match, = search(self.rows, "饮品是什么")
        self.assertEqual(match["source"], "记住：饮品=乌龙茶")
        self.assertEqual(match["time"], "2023-11-14T22:14:19+00:00")

    def test_replaced_assistant_and_unrelated_terms_do_not_populate_context(self):
        for query in ("拿铁", "雨天", "滑雪板"):
            with self.subTest(query=query):
                self.assertEqual(search(self.rows, query), [])

    def test_negative_and_tentative_preferences(self):
        row = dict(self.rows[1], Tentative=True)
        self.assertEqual(search([row], "饮品"), [])
        row.update(Tentative=False, Disliked=True, Text="我不喜欢喝乌龙茶了")
        result, = search([row], "饮品")
        self.assertIn("不喜欢乌龙茶", result["preference"])


if __name__ == "__main__":
    unittest.main()
