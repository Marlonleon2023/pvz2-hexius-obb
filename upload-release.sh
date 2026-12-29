#!/usr/bin/env bash
set -euo pipefail

# Sube los assets de release/obb-502-v1 a GitHub Releases con barra de progreso.
# Uso desde Git Bash:
#   cd "/c/Users/Marlon Leon/Downloads/PVZ2_Modding/PVZ2_Archivos_Juego/pvz2-hexius-obb"
#   bash upload-release.sh
# Variables opcionales: OWNER, REPO, TAG, TITLE, BODY
# Argumento opcional 1: carpeta de assets (por defecto release/$TAG)

OWNER="${OWNER:-Marlonleon2023}"
REPO="${REPO:-pvz2-hexius-obb}"
TAG="${TAG:-obb-502-v1}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DIR="${1:-$SCRIPT_DIR/release/$TAG}"
DEFAULT_TITLE="$(printf '%s' "$TAG" | sed -E 's/^obb-([0-9]+)-v([0-9]+)$/OBB \1 v\2/')"
TITLE="${TITLE:-$DEFAULT_TITLE}"
BODY="${BODY:-Partes del OBB de PVZ2 Hexius. Revisa hexius_obb.json para tamanos y SHA-256.}"

if [[ ! -d "$DIR" ]]; then
    echo "ERROR: No existe la carpeta de assets: $DIR" >&2
    exit 1
fi

TOKEN="$(printf 'protocol=https\nhost=github.com\n\n' | git credential fill | tr -d '\r' | sed -n 's/^password=//p' | head -n 1)"
if [[ -z "$TOKEN" ]]; then
    echo "ERROR: No se pudo obtener la credencial de GitHub con 'git credential fill'." >&2
    exit 1
fi

api() {
    curl -sS --fail-with-body \
        -H "Authorization: Bearer $TOKEN" \
        -H "Accept: application/vnd.github+json" \
        -H "X-GitHub-Api-Version: 2022-11-28" \
        "$@"
}

echo "Buscando release $TAG en $OWNER/$REPO..."
RELEASES_JSON="$(api "https://api.github.com/repos/$OWNER/$REPO/releases?per_page=100")"
RELEASE_ID="$(printf '%s' "$RELEASES_JSON" | python -c '
import json, sys
tag = sys.argv[1]
rels = json.load(sys.stdin)
rel = next((r for r in rels if r.get("tag_name") == tag), None)
print(rel["id"] if rel else "")
' "$TAG" | tr -d '\r')"

if [[ -z "$RELEASE_ID" ]]; then
    echo "Creando release borrador $TAG..."
    CREATE_BODY="$(python -c '
import json, sys
print(json.dumps({
    "tag_name": sys.argv[1],
    "target_commitish": "main",
    "name": sys.argv[2],
    "body": sys.argv[3],
    "draft": True,
    "prerelease": False
}))
' "$TAG" "$TITLE" "$BODY")"
    CREATED_JSON="$(api -X POST -H "Content-Type: application/json" -d "$CREATE_BODY" \
        "https://api.github.com/repos/$OWNER/$REPO/releases")"
    RELEASE_ID="$(printf '%s' "$CREATED_JSON" | python -c 'import json,sys; print(json.load(sys.stdin)["id"])' | tr -d '\r')"
fi

echo "Release id=$RELEASE_ID"
shopt -s nullglob
PARTS=("$DIR"/obb.part*)
if [[ ${#PARTS[@]} -eq 0 ]]; then
    echo "ERROR: No hay partes obb.part* en $DIR" >&2
    exit 1
fi
FILES=("$DIR/hexius_obb.json" "$DIR/SHA256SUMS.txt" "${PARTS[@]}")

for FILE in "${FILES[@]}"; do
    NAME="$(basename "$FILE")"
    if [[ ! -f "$FILE" ]]; then
        echo "ERROR: Falta el archivo: $FILE" >&2
        exit 1
    fi
    SIZE="$(stat -c%s "$FILE")"

    ASSETS_JSON="$(api "https://api.github.com/repos/$OWNER/$REPO/releases/$RELEASE_ID/assets?per_page=100")"
    ASSET_INFO="$(printf '%s' "$ASSETS_JSON" | python -c '
import json, sys
name = sys.argv[1]
assets = json.load(sys.stdin)
a = next((x for x in assets if x.get("name") == name), None)
if a:
    print("%s\t%s\t%s" % (a["id"], a.get("state", ""), a.get("size", 0)))
' "$NAME" | tr -d '\r')"

    if [[ -n "$ASSET_INFO" ]]; then
        IFS=$'\t' read -r AID ASTATE ASIZE <<< "$ASSET_INFO"
        if [[ "$ASTATE" == "uploaded" && "$ASIZE" == "$SIZE" ]]; then
            echo "OK $NAME ya estaba subido ($SIZE bytes); se omite."
            continue
        fi
        echo "Borrando asset previo $NAME (id=$AID estado=$ASTATE)..."
        api -X DELETE "https://api.github.com/repos/$OWNER/$REPO/releases/assets/$AID" >/dev/null
    fi

    echo "Subiendo $NAME ($SIZE bytes)..."
    UPLOAD_URL="https://uploads.github.com/repos/$OWNER/$REPO/releases/$RELEASE_ID/assets?name=$NAME"
    RESPONSE="$(curl -sS --fail-with-body --progress-bar \
        -X POST \
        -H "Authorization: Bearer $TOKEN" \
        -H "Accept: application/vnd.github+json" \
        -H "X-GitHub-Api-Version: 2022-11-28" \
        -H "Content-Type: application/octet-stream" \
        --upload-file "$FILE" \
        "$UPLOAD_URL")"
    echo
    REMOTE_SIZE="$(printf '%s' "$RESPONSE" | python -c 'import json,sys; print(json.load(sys.stdin).get("size", ""))' | tr -d '\r')"
    if [[ "$REMOTE_SIZE" != "$SIZE" ]]; then
        echo "ERROR: tamano remoto incorrecto para $NAME ($REMOTE_SIZE != $SIZE)" >&2
        exit 1
    fi
    echo "OK $NAME subido ($REMOTE_SIZE bytes)."
done

echo "Publicando release $TAG..."
api -X PATCH -H "Content-Type: application/json" -d '{"draft":false}' \
    "https://api.github.com/repos/$OWNER/$REPO/releases/$RELEASE_ID" >/dev/null
echo "Listo: https://github.com/$OWNER/$REPO/releases/tag/$TAG"
