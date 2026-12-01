import argparse
import json
import re
import sys

UNNAMED_KINDS = {"Number", "Address"}

STATUS_LETTERS = {"Confirmed": "C", "Typed": "T", "Conflict": "X", "New": "N", "Not Seen": "U"}

MAXIMUM_EVIDENCE = 180

MAXIMUM_WRITERS = 3

MAXIMUM_READERS = 3


def load(path):
    with open(path, encoding="utf-8") as stream:
        return json.load(stream)


def is_pointer_like(field):
    inferred = field.get("inferred")

    return inferred is not None and inferred["value"] not in UNNAMED_KINDS


def count_statuses(item):
    counts = {status: 0 for status in STATUS_LETTERS}

    for field in item["fields"]:
        counts[field["status"]] += 1

    return counts


def get_layout_targets(document):
    targets = set()

    for item in document["classes"]:
        if not item["inLayout"]:
            continue

        for field in item["fields"]:
            if (inferred := field.get("inferred")) and inferred.get("target"):
                targets.add(inferred["target"])

    return targets


def get_matches(document, item):
    return [m for m in document.get("matches", []) if m["class"] == item["class"]]


def get_priority(item, document, layout_classes, layout_targets):
    counts = count_statuses(item)

    match_issues = sum(1 for m in get_matches(document, item) if m["status"] != "Confirmed")

    named_new = sum(1 for f in item["fields"]
                    if f["status"] == "New" and is_pointer_like(f) and f["inferred"]["confidence"] != "Low")

    base_issues = sum(1 for b in document["bases"]
                      if b["class"] == item["class"] and b["status"] != "Confirmed" and b.get("layoutBase"))

    weight = 25 * match_issues + 20 * counts["Conflict"] + 10 * counts["Typed"] + 15 * base_issues + named_new

    reached = any(origin.split(" ")[0] in layout_classes for origin in item["origins"])

    if item["inLayout"] and (match_issues or counts["Conflict"] or counts["Typed"] or base_issues):
        tier = 1
    elif item["inLayout"] and named_new:
        tier = 2
    elif not item["inLayout"] and (match_issues or item["class"] in layout_targets or item["structure"] in layout_targets
                                   or reached):
        tier = 3
    else:
        tier = 4

    return tier, weight, counts


def get_queue(document, everything):
    layout_classes = {c["class"] for c in document["classes"] if c["inLayout"]}

    layout_targets = get_layout_targets(document)

    rows = []

    for item in document["classes"]:
        tier, weight, counts = get_priority(item, document, layout_classes, layout_targets)

        if tier < 4 or everything:
            rows.append((tier, weight, item, counts))

    rows.sort(key=lambda r: (r[0], -r[1], r[2]["class"]))

    return rows


def command_queue(document, arguments):
    for tier, weight, item, counts in get_queue(document, arguments.everything)[:arguments.limit]:
        summary = " ".join(f"{STATUS_LETTERS[s]}{n}" for s, n in counts.items() if n)

        origin = f" from {item['origins'][0]}" if item["origins"] else ""

        layout = "layout" if item["inLayout"] else "not in layout"

        print(f"tier {tier} {weight:4} {item['class']} ({item['instances']} instances, {layout}) {summary}{origin}")


def find_class(document, name):
    matches = [c for c in document["classes"] if c["class"] == name or c["structure"] == name]

    if not matches:
        sys.exit(f"No class {name} in the evidence")

    return matches


def describe_field(field):
    parts = [f"{field['offset']:<7}{field['status']:<10}"]

    if layout := field.get("layout"):
        declared = f" from {layout['declaredIn']}" if layout.get("declaredIn") else ""

        parts.append(f"layout {layout['name']} {layout['fieldType']}{declared}")

    if inferred := field.get("inferred"):
        parts.append(f"inferred {inferred['name']} {inferred['fieldType']} {inferred['confidence']} x{inferred['instances']}")

        if inferred.get("declaredIn"):
            parts.append(f"set by {inferred['declaredIn']} constructor")

        if inferred.get("interface"):
            parts.append(f"interface {inferred['interface']}")

        if inferred["writers"]:
            parts.append("writers " + ", ".join(inferred["writers"][:MAXIMUM_WRITERS]))

        if inferred["evidence"]:
            parts.append(inferred["evidence"][:MAXIMUM_EVIDENCE])

    if field.get("readers"):
        parts.append("readers " + ", ".join(field["readers"][:MAXIMUM_READERS]))

    if field.get("readSizes"):
        parts.append("read as " + ", ".join(f"{s['size']} at {s['offset']} x{s['count']}" for s in field["readSizes"]))

    if field.get("note"):
        parts.append(field["note"])

    return " | ".join(parts)


def describe_match(match):
    parts = [f"{match['offset']:<7}{match['status']:<10}"]

    if layout := match.get("layout"):
        parts.append(f"layout {layout['name']} {layout['fieldType']}")

    if match.get("embeddedIn"):
        parts.append(f"embedded {match['embeddedIn']} {match['embeddedOffset']}")

    parts.append(f"known {match['name']} {match['fieldType']} ({match['size']}) {match['confidence']} x{match['instances']}")

    if match["writers"]:
        parts.append("writers " + ", ".join(match["writers"][:MAXIMUM_WRITERS]))

    parts.append(match["evidence"][:MAXIMUM_EVIDENCE])

    if match.get("note"):
        parts.append(match["note"])

    return " | ".join(parts)


def command_class(document, arguments):
    for item in find_class(document, arguments.name):
        layout = "in layout" if item["inLayout"] else "not in layout"

        print(f"{item['class']} ({item['structure']}, {layout}, {item['instances']} instances, {item['size']} bytes)")

        if item["chain"]:
            print("  constructed as " + " > ".join(item["chain"]))

        for origin in item["origins"]:
            print(f"  reached from {origin}")

        for base in document["bases"]:
            if base["class"] == item["class"]:
                print(f"  base {base['base']} {base['status']} (layout {base.get('layoutBase') or 'none'})")

        for match in get_matches(document, item):
            print("  " + describe_match(match))

        for field in item["fields"]:
            hidden = field["status"] == "Confirmed" and field.get("note") != "Writers Differ"

            if arguments.all or not hidden:
                print("  " + describe_field(field))


def command_bases(document, arguments):
    for base in document["bases"]:
        if arguments.status is None or base["status"] == arguments.status:
            print(f"{base['status']:<10}{base['class']} : {base['base']} (layout {base.get('layoutBase') or 'none'})")


def command_matches(document, arguments):
    for match in document.get("matches", []):
        if arguments.status is None or match["status"] == arguments.status:
            print(f"{match['class']} " + describe_match(match))


def command_find(document, arguments):
    pattern = re.compile(arguments.text, re.IGNORECASE)

    for item in document["classes"]:
        for field in item["fields"]:
            text = json.dumps(field)

            if pattern.search(text):
                print(f"{item['class']} " + describe_field(field))


def command_unreviewed(document, arguments):
    reviewed = set()

    with open(arguments.reviewed, encoding="utf-8") as stream:
        for line in stream:
            if line.startswith("# Class: "):
                reviewed.add(line[len("# Class: "):].strip())

    for tier, weight, item, _ in get_queue(document, False):
        if item["structure"] not in reviewed and item["class"] not in reviewed:
            print(f"tier {tier} {weight:4} {item['class']}")


def main():
    parser = argparse.ArgumentParser(description="Query a layout inference evidence file")

    parser.add_argument("evidence", help="the <Layout>.evidence.json file the inference tool wrote")

    commands = parser.add_subparsers(dest="command", required=True)

    queue = commands.add_parser("queue", help="classes to review, most important first")

    queue.add_argument("--limit", type=int, default=40)

    queue.add_argument("--everything", action="store_true", help="include classes nothing in the layout leads to")

    item = commands.add_parser("class", help="one class's fields and inheritance")

    item.add_argument("name")

    item.add_argument("--all", action="store_true", help="include confirmed fields")

    bases = commands.add_parser("bases", help="inheritance from constructor order")

    bases.add_argument("--status", choices=["Confirmed", "New", "Conflict"])

    matches = commands.add_parser("matches", help="fields holding a value a probe put in the trace")

    matches.add_argument("--status", choices=["Confirmed", "New", "Conflict"])

    find = commands.add_parser("find", help="fields whose evidence matches a regular expression")

    find.add_argument("text")

    unreviewed = commands.add_parser("unreviewed", help="queued classes the reviewed file has no section for")

    unreviewed.add_argument("reviewed")

    arguments = parser.parse_args()

    document = load(arguments.evidence)

    {"queue": command_queue,
     "class": command_class,
     "bases": command_bases,
     "matches": command_matches,
     "find": command_find,
     "unreviewed": command_unreviewed}[arguments.command](document, arguments)


if __name__ == "__main__":
    main()
