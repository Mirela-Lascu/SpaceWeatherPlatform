#!/bin/sh
# Checks that each service user can open its own database and no other.
# Run from the repository root while the containers are running:
#   docker compose exec -T postgres sh /checks/check-isolation.sh
set -eu

password_of() {
  case "$1" in
    observation)  echo "$OBSERVATION_DB_PASSWORD" ;;
    assessment)   echo "$ASSESSMENT_DB_PASSWORD" ;;
    subscription) echo "$SUBSCRIPTION_DB_PASSWORD" ;;
    notification) echo "$NOTIFICATION_DB_PASSWORD" ;;
  esac
}

services="observation assessment subscription notification"
failed=0
for user in $services; do
  for database in $services; do
    if output=$(PGPASSWORD="$(password_of "$user")" psql -h 127.0.0.1 -U "$user" -d "$database" -c 'SELECT 1' 2>&1); then
      actual=allowed
    else
      # Only a missing right counts as "denied"; any other error is a failure.
      case "$output" in
        *"permission denied for database"*) actual=denied ;;
        *) actual="error: $output" ;;
      esac
    fi
    if [ "$user" = "$database" ]; then expected=allowed; else expected=denied; fi
    if [ "$actual" != "$expected" ]; then
      echo "FAIL: $user -> $database: expected $expected, got $actual"
      failed=1
    fi
  done
done

[ "$failed" -eq 0 ] && echo "OK: each user can open only its own database"
exit "$failed"
