#!/usr/bin/env bash
# Fills a throwaway preview database with a few members and point changes so pages have something
# to show. Talks to the running API (Development seeds the admin/password Owner).
# Usage: seed.sh <api base url>
set -euo pipefail
api="${1:?api base url}"

token=$(curl -fsS -X POST "$api/auth/login" -H 'content-type: application/json' \
  -d '{"username":"admin","password":"password"}' | sed -E 's/.*"token":"([^"]+)".*/\1/')
auth=(-H "authorization: Bearer $token" -H 'content-type: application/json')

# id, Discord name, RSN
members=(
  "200000000000000001 alice Zezima"
  "200000000000000002 bob Woox"
  "200000000000000003 carol Lynx_Titan"
)
for m in "${members[@]}"; do
  read -r id name rsn <<<"$m"
  curl -fsS -X POST "$api/admin/create" "${auth[@]}" \
    -d "{\"discordAccount\":{\"discordId\":\"$id\",\"username\":\"$name\"},\"runescapeAccounts\":[{\"username\":\"$rsn\"}]}" >/dev/null
done

add() { curl -fsS -X POST "$api/users/$1/points/add" "${auth[@]}" -d "{\"points\":$2,\"reason\":\"$3\"}" >/dev/null; }
remove() { curl -fsS -X POST "$api/users/$1/points/remove" "${auth[@]}" -d "{\"points\":$2,\"reason\":\"$3\"}" >/dev/null; }

add 200000000000000001 25 "Hosted a bossing night"
add 200000000000000001 10 "Event participation"
add 200000000000000002 40 "Raids teaching"
add 200000000000000003 15 "Screenshot contest winner"
remove 200000000000000002 5 "Points correction"
add 200000000000000003 30 "Clan event: first place"
echo "Seeded 3 members and 6 point changes."
