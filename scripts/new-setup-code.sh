#!/bin/sh
set -eu

if [ "$#" -gt 1 ]; then
    echo "Usage: new-setup-code.sh [valid-for-hours]" >&2
    exit 2
fi

valid_for_hours="${1:-1}"
case "$valid_for_hours" in
    ''|*[!0-9]*)
        echo "The lifetime must be a whole number from 1 to 168 hours." >&2
        exit 2
        ;;
esac

if [ "$valid_for_hours" -lt 1 ] || [ "$valid_for_hours" -gt 168 ]; then
    echo "The lifetime must be from 1 to 168 hours." >&2
    exit 2
fi

data_directory="/home/will/.local/share/reallycool-backend/data"
backend="/home/will/.local/share/reallycool-backend/app/reallycool-backend"

if [ ! -x "$backend" ]; then
    echo "The active backend executable could not be found." >&2
    exit 1
fi

umask 077
exec env REALLYCOOL_DATA_DIR="$data_directory" "$backend" create-code "$valid_for_hours"
