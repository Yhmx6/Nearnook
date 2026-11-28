"""Query active WhaleChat preferences with the pinned MerZlin keyword baseline."""
import argparse
import json
from datetime import datetime, timezone
from pathlib import Path
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "vendor" / "merzlin"))
from memory_recall import recall


def search(rows, query):
    entries = []
    for index, row in enumerate(rows):
        key, value = row.get("PreferenceKey"), row.get("PreferenceValue")
        if row.get("Mine") is not True or row.get("Tentative") or not key or not value:
            continue
        if row.get("Disliked"):
            value = "不喜欢" + value
        match = re.fullmatch(r"/Date\((-?\d+)(?:[+-]\d{4})?\)/", row["When"])
        if not match:
            raise ValueError("偏好来源的时间格式有误")
        created = datetime.fromtimestamp(int(match[1]) / 1000, timezone.utc)
        entries.append({"id": str(index), "text": f"{key}：{value}", "source": "manual",
                        "layer": "fact", "created_at": created.isoformat()})
    result = recall(entries, query)
    return [{"preference": e["text"], "source": rows[int(e["id"])]["Text"],
             "time": e["created_at"]} for e in result.entries]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="用中文关键词检索已明确保存的偏好，最多返回三项及其出处。")
    parser.add_argument("history", type=Path, help="WhaleChat 的 conversation.json 路径")
    parser.add_argument("query", help="要检索的问题")
    args = parser.parse_args()
    try:
        with args.history.open(encoding="utf-8-sig") as data:
            matches = search(json.load(data), args.query)
        print(json.dumps(matches, ensure_ascii=False, indent=2))
    except (OSError, ValueError, KeyError, TypeError, AttributeError, OverflowError) as error:
        parser.exit(1, f"无法检索：{error}\n")
