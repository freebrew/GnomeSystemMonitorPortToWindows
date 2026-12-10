#!/usr/bin/env bash
# Apex Core beforeShellExecution guardrail hook.
# Reads Cursor hook JSON from stdin and emits {"permission": "allow"|"ask"|"deny", ...}.
# Enforces Bruno's 2026-12-01 policy:
#   - deny: Virtualmin remote.cgi, destructive virtualmin commands, rsync --delete on public_html
#   - ask:  metered RunPod GPU start/create/delete, destructive or billing gcloud commands
#   - allow: everything else (read-only diagnostics, normal deploys without --delete, etc.)
set -euo pipefail

exec python3 -c '
import json
import re
import sys

try:
    payload = json.load(sys.stdin)
except Exception:
    print(json.dumps({"permission": "allow"}))
    sys.exit(0)

command = payload.get("command")
if not isinstance(command, str) or not command.strip():
    print(json.dumps({"permission": "allow"}))
    sys.exit(0)

DENY_RULES = (
    (
        re.compile(r"/virtual-server/remote\.cgi\b", re.IGNORECASE),
        "Blocked by Apex Ops policy: Virtualmin remote.cgi (master-administrator API) is forbidden. "
        "Use the limited non-root Virtualmin account and allow-listed wrapper instead.",
    ),
    (
        re.compile(
            r"\bvirtualmin\s+(?:delete-[a-z0-9-]+|disable-feature|restore-domain)\b",
            re.IGNORECASE,
        ),
        "Blocked by Apex Ops policy (delete): destructive Virtualmin commands are never on the "
        "allow-list. Draft an approval request with the exact command for Bruno to run.",
    ),
    (
        re.compile(
            r"\brsync\b(?=.*--delete(?:-[a-z-]+)?\b)(?=.*public_html\b)",
            re.IGNORECASE,
        ),
        "Blocked by Apex Ops policy (delete): never pass --delete when syncing into public_html, "
        "because it holds Virtualmin-managed entries (icon/, awstats*, cgi-bin/, stats/).",
    ),
)

ASK_RULES = (
    (
        re.compile(
            r"\brunpodctl\s+(?:(?:pod\s+(?:create|start|delete|remove))|"
            r"(?:(?:create|start|remove)\s+pod)|"
            r"(?:network-volume\s+delete))\b",
            re.IGNORECASE,
        ),
        "Apex Ops approval required (spend_money / metered_usage or delete): starting RunPod GPU "
        "time or deleting pods/volumes requires Bruno\x27s approval first.",
    ),
    (
        re.compile(
            r"\bgcloud\s+(?:billing\b|projects\s+delete\b|"
            r"(?:compute|sql)\s+instances\s+(?:create|delete)\b|"
            r"storage\s+rm\b|artifacts\s+repositories\s+delete\b|"
            r"iam\s+service-accounts\s+delete\b)",
            re.IGNORECASE,
        ),
        "Apex Ops approval required (delete or spend_money): gcloud delete, billing, and paid "
        "instance creation commands require Bruno\x27s approval first.",
    ),
    (
        re.compile(r"\bgcloud\b.*\bsecrets\s+delete\b", re.IGNORECASE),
        "Apex Ops approval required (delete): gcloud secrets delete destroys a secret. "
        "Ask Bruno before running it.",
    ),
    (
        re.compile(r"\bgcloud\b.*\bsecrets\s+versions\s+destroy\b", re.IGNORECASE),
        "Apex Ops approval required (delete): gcloud secrets versions destroy removes a version. "
        "Ask Bruno before running it.",
    ),
    (
        re.compile(
            r"(?=.*(?:\.github/workflows/|\bruns-on\s*:))"
            r"(?=.*(?:\bmacos-|\bwindows-|\bubuntu-\d+(?:\.\d+)?-\d+-cores\b))",
            re.IGNORECASE | re.DOTALL,
        ),
        "Apex Ops approval required: writing a macOS or paid runner into a workflow needs Bruno. "
        "ubuntu-latest does not.",
    ),
)

for pattern, reason in DENY_RULES:
    if pattern.search(command):
        print(
            json.dumps(
                {
                    "permission": "deny",
                    "user_message": reason,
                    "agent_message": reason,
                }
            )
        )
        sys.exit(0)

for pattern, reason in ASK_RULES:
    if pattern.search(command):
        print(
            json.dumps(
                {
                    "permission": "ask",
                    "user_message": reason,
                    "agent_message": reason,
                }
            )
        )
        sys.exit(0)

print(json.dumps({"permission": "allow"}))
'
