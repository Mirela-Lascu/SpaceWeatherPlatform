# Space weather early warning and notification platform
- Architecture: SOA in C#. Use .NET 10 (net10.0), not .NET 11.
- Course requirements: docs/requirements.pdf.
- I develop on Windows (PowerShell). The project must also run on other
  operating systems with "docker compose up".
- The files in samples/ are real NOAA SWPC responses. Build DTOs and
  parsers from them, not from memory. Read only a few records of each,
  and commit trimmed copies as test fixtures.
- For solar wind, use only records where "active" is true.
- Keep prediction behind an interface, so a Python time-series model can
  be added later. Do not build or call that model now.
- The repository is public. Never commit secrets.
- I must defend this project, so explain your decisions simply.
- Read docs/plan.md before starting work, and update its "Progress" section
  after each step.
