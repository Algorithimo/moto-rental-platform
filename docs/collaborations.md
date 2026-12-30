# Collaborations

Draft: the first collaboration, to see the drawing on GitHub.

### COL-02 Register a motorcycle and store its notification

**System use cases:** SUC-03, SUC-07.

**Starts when:** the administrator sends a new motorcycle. **Ends when:** the worker has stored the notification, or found that there is none to store.

```mermaid
sequenceDiagram
  autonumber
  actor Admin as Administrator
  participant A as API
  participant D as PostgreSQL
  participant W as Worker
  participant R as RabbitMQ
  Admin->>A: POST /api/admin/motorcycles
  A->>D: asks whether a motorcycle has the plate
  A->>D: stores the motorcycle and the event in one commit
  A-->>Admin: 201 with the motorcycle
  Note over W: later, by itself
  W->>D: takes the sending lock and reads the waiting events in order
  W->>R: publishes one event
  R-->>W: confirms that the event is in a queue
  W->>D: at the end of the round, marks what was sent and commits
  R->>W: delivers the event
  Note over W,R: the delivery may come before the mark of step 8
  W->>D: for the cutoff year, looks for the id of the event
  W->>D: for the cutoff year and a new id, stores the notification
  W->>D: in the same commit, the row that tells the screens
  W->>R: acknowledges the delivery
```
