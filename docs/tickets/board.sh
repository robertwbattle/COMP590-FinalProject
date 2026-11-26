#!/bin/sh
# Ticket board: prints every ticket's status and whether it can be started now.
#   sh docs/tickets/board.sh           all tickets
#   sh docs/tickets/board.sh --ready   only tickets you can claim right now
# Reads the ticket files in your current checkout, so pull main first.

dir=$(cd "$(dirname "$0")" && pwd)

case "${1:-}" in
  "" | --all) mode=all ;;
  --ready) mode=ready ;;
  -h | --help) sed -n '2,5p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
  *) echo "unknown option: $1 (try --help)" >&2; exit 2 ;;
esac

set -- "$dir"/[A-Z][A-Z][A-Z]-[0-9][0-9]-*.md
if [ ! -e "$1" ]; then
  echo "no tickets found in $dir" >&2
  exit 1
fi

awk -v mode="$mode" '
function trim(s) { gsub(/^[ \t"]+|[ \t"]+$/, "", s); return s }

# Sort key: priority, then track order, then ticket number.
function sortkey(i,   id, tr) {
  id = val[i, "id"]; tr = substr(id, 1, 3)
  return val[i, "priority"] sprintf("%02d", (tr in order) ? order[tr] : 99) substr(id, 5)
}

{ sub(/\r$/, "") }

FNR == 1 { fm = 0; n++ }

/^---[ \t]*$/ { fm++; next }

fm == 1 {
  p = index($0, ":")
  if (p == 0) next
  k = trim(substr($0, 1, p - 1))
  val[n, k] = trim(substr($0, p + 1))
}

END {
  split("FND WLD ENM WPN DRN GFL AUD SCN REL", tracks, " ")
  for (t = 1; t <= 9; t++) order[tracks[t]] = t

  lock = ""
  for (i = 1; i <= n; i++) {
    id = val[i, "id"]
    st[id] = val[i, "status"]
    if (val[i, "scene_lock"] == "true" && st[id] == "In progress")
      lock = lock (lock == "" ? "" : ", ") id
  }

  for (i = 1; i <= n; i++) idx[i] = i
  for (i = 2; i <= n; i++)
    for (j = i; j > 1 && sortkey(idx[j - 1]) > sortkey(idx[j]); j--) {
      tmp = idx[j]; idx[j] = idx[j - 1]; idx[j - 1] = tmp
    }

  fmt = "%-7s %-3s %-12s %-14s %-48s %s\n"
  printf fmt, "ID", "PRI", "STATUS", "ASSIGNEE", "TITLE", "CAN START?"
  shown = 0; ready = 0
  for (x = 1; x <= n; x++) {
    i = idx[x]; id = val[i, "id"]; s = st[id]
    pri = val[i, "priority"]

    b = val[i, "blocked_by"]; gsub(/[][ ]/, "", b)
    waiting = ""
    nb = split(b, deps, ",")
    for (d = 1; d <= nb; d++)
      if (deps[d] != "" && st[deps[d]] != "Done")
        waiting = waiting (waiting == "" ? "" : " ") deps[d]

    isready = 0
    if (s == "Done") note = "done"
    else if (s == "In progress") note = "in progress"
    else if (waiting != "") note = "waiting on " waiting
    else if (val[i, "scene_lock"] == "true" && lock != "") note = "after scene lock (" lock ")"
    else { note = "READY"; isready = 1 }

    total[pri]++
    if (s == "Done") done[pri]++
    if (isready) ready++

    if (mode == "ready" && !isready) continue

    who = val[i, "assignee"]; if (who == "") who = "-"
    title = val[i, "title"]; if (length(title) > 47) title = substr(title, 1, 44) "..."
    if (val[i, "scene_lock"] == "true") note = note " [scene lock]"
    printf fmt, id, pri, s, who, title, note
    shown++
  }

  print ""
  line = "Done:"
  split("P0 P1 P2", prios, " ")
  for (p = 1; p <= 3; p++)
    if (total[prios[p]] > 0) line = line sprintf("  %s %d/%d", prios[p], done[prios[p]] + 0, total[prios[p]])
  print line
  print "Ready to claim: " ready
  print "Scene lock: " (lock == "" ? "free" : "held by " lock)
}
' "$@"
