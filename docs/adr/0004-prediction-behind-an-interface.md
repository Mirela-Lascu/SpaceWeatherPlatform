# ADR-0004: Prediction behind an interface

**Status:** accepted, 2027-01-02

## Context

The platform warns people before a storm, so it needs a prediction of Kp. NOAA publishes one for the next three days. Later, a time-series model written in Python may give a better one. That model does not exist yet, and the project must be complete without it.

## Decision

Assessment gets its prediction through one interface in `Core`, `IStormPredictor`: it receives the measurements and returns the expected Kp for the coming 3-hour periods.

- Today there is one implementation, `NoaaForecastPredictor`, which uses NOAA's own forecast.
- `PredictedKpRule` receives only the numbers. It does not know where they come from.
- The interface is asynchronous, because a model in another language would be called over the network.

To add the Python model, we write its contract in `contracts/`, add one class in `Assessment.Api` that calls it, and change one line in `Program.cs`. The rules, the warning policy and the other services stay the same. The model can read its input from Observation's documented REST API.

## Alternatives

- **Use NOAA's forecast directly in the rule.** One interface less. Rejected because the rule would have to change with every new source, and could not be tested with an invented prediction.
- **Build the Python service now.** Shows the idea in practice. Rejected because training and checking a model is a project of its own, and a fake one would prove nothing.
- **A fifth service for predictions.** Independent from Assessment. Rejected for now because it would only pass on NOAA's numbers.

## Consequences

**We gain:** a model can be added or removed in one place; the rules are tested in milliseconds with any prediction.

**We pay:**

| Cost | How we handle it |
|---|---|
| An interface with only one implementation today | It is small, and a test already uses a second implementation |
| We guess what a future model needs | The interface uses only domain terms: measurements in, Kp per period out |
| A model called over the network can fail, which NOAA's forecast cannot | Its class must then return NOAA's forecast instead, so that the other rules still work |
