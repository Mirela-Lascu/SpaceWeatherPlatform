#!/bin/sh
# Creates one database and one user per service.
# PostgreSQL runs this only once, when its data volume is empty.
set -eu

create_service_database() {
  service="$1"
  password="$2"

  psql -v ON_ERROR_STOP=1 -v service="$service" -v password="$password" \
       --username "$POSTGRES_USER" --dbname postgres <<'SQL'
CREATE USER :"service" WITH PASSWORD :'password';
CREATE DATABASE :"service" OWNER :"service";
-- By default every user may connect to every database. Remove that right.
REVOKE CONNECT ON DATABASE :"service" FROM PUBLIC;
SQL
}

create_service_database observation  "$OBSERVATION_DB_PASSWORD"
create_service_database assessment   "$ASSESSMENT_DB_PASSWORD"
create_service_database subscription "$SUBSCRIPTION_DB_PASSWORD"
create_service_database notification "$NOTIFICATION_DB_PASSWORD"
