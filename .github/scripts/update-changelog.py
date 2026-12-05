"""Append a published GitHub release once, using its actual publication date."""

import json
import sys
from datetime import datetime
from pathlib import Path


def main(release_path: Path, changelog_path: Path) -> None:
    release = json.loads(release_path.read_text(encoding="utf-8"))
    if release["isDraft"] or not release["publishedAt"]:
        raise SystemExit("Only published releases can be added to the changelog.")

    tag = release["tagName"]
    if not tag or any(character.isspace() for character in tag):
        raise SystemExit("The release tag is missing or malformed.")

    changelog = changelog_path.read_text(encoding="utf-8")
    heading_prefix = f"## {tag} - "
    if any(line.startswith(heading_prefix) for line in changelog.splitlines()):
        print(f"{tag} is already in the changelog.")
        return

    published = datetime.fromisoformat(release["publishedAt"]).date()
    notes = (release.get("body") or "").strip() or "See the published GitHub release for details."
    updated = f"{changelog.rstrip()}\n\n{heading_prefix}{published}\n\n{notes}\n"
    changelog_path.write_text(updated, encoding="utf-8", newline="\n")
    print(f"Added {tag} to {changelog_path}.")


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
