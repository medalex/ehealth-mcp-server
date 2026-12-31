# E-health review MCP server

The tools of the prescription review, served over the Model Context Protocol (MCP), for the evaluation of the paper
"Supporting Physician Awareness with an AI Agent in Inter-Organizational E-Health Processes". An agent runtime starts
the server for one review and calls its tools: it reads the prescription policy, requests the patient's records from
each data source, and submits the review signal. The server writes an audit log of everything the agent received and
submitted, which the evaluation checks (SHACL and oracle, in
[ai-agent-evaluation](https://github.com/medalex/ai-agent-evaluation)).

All patients, records and sources are synthetic. Not medical advice.

## Tools

| Tool | Input | Answer |
|---|---|---|
| `get_policy` | `medication` | The policy for the medication, read from the DKG through MFSSIA: the facts to confirm, the rule of each fact, the medication classes and the accepted unit conversions |
| `get_records` | `source_id` | The records of the review's patient from one source. Access is requested from MFSSIA on behalf of the physician first; with the access token the source is asked. A PDF the patient uploaded comes as a resource of its own |
| `submit_signal` | `idempotency_key` and the review signal | `{"submitted": true}` when the signal is accepted |

Every answer is a JSON object, as text and as `structuredContent`; an error is `{"error": "..."}` with `isError`.
The input schemas use no `$ref`, `anyOf` or `oneOf`, and every object lists its properties and allows no others.
The instructions of the review come with `initialize`.

One server process serves one review: the patient, the physician and the condition of the evaluation are fixed when
it starts, so the agent can reach the records of no one else.

### Conditions of the evaluation

| | `get_records` gives only the records | `get_records` also gives the state of the source and its reason |
|---|---|---|
| The signal is the review signal only | B | C1 |
| The signal also declares `relied_on` and `missed` | C2 | C3 |

### submit_signal and its idempotency key

A review has one signal. If the answer to a call is lost, the agent runtime repeats the call with the same key and
arguments, and gets the same answer without a second signal:

| Call | Answer | Kept |
|---|---|---|
| No signal kept yet | accepted | the key, all the arguments and the result |
| Same key, all arguments the same | the kept result again | nothing new |
| Same key, any argument differs (added or left out included) | error naming the arguments that differ | nothing |
| Another key | error: the signal was already submitted | nothing |

The kept signal is a file (`Review:SignalStore`), written atomically and decided under a file lock, so this holds
after a restart of the server and for calls at the same time, also from two server processes of one review.

## Configuration

Given as arguments (`--Review:PatientDid=...`) or environment variables (`Review__PatientDid=...`).

| Setting | Meaning |
|---|---|
| `Review:PatientDid` | The patient, `did:mfssia:patient:<uuid>` (required) |
| `Review:PhysicianId` | The physician on whose behalf access is requested (required) |
| `Review:Condition` | `B`, `C1`, `C2` or `C3` (default `C3`) |
| `Review:RunId` | The run under which MFSSIA records its access decisions |
| `Review:AuditLog` | The file the audit log is appended to |
| `Review:SignalStore` | The file the accepted signal is kept in (default: the audit log's path + `.signal.json`; one of the two is required) |
| `MfssiaUrl` | The MFSSIA API (default `http://localhost:4000/api`) |
| `Sources:<id>` | The base URL of each source the review covers, by source id (at least one) |

A wrong setting stops the server at the start, with every problem on stderr.

## Running

The server speaks MCP over stdio: stdout carries the protocol only, every log goes to stderr. The agent runtime
starts it, from the image or from a build (.NET 10):

```sh
docker run -i --rm -v "$PWD/runs:/runs" ghcr.io/medalex/ehealth-mcp-server:latest \
  --Review:PatientDid=did:mfssia:patient:00000000-0000-0000-0000-000000000001 \
  --Review:PhysicianId=00000000-0000-0000-0002-000000000001 \
  --Review:Condition=C3 --Review:RunId=run-1 --Review:AuditLog=/runs/run-1/audit.ndjson \
  --MfssiaUrl=http://host.docker.internal:4000/api \
  --Sources:hospital=http://host.docker.internal:5101 --Sources:lab-a=http://host.docker.internal:5102

dotnet build -c Release
dotnet src/EHealth.McpServer/bin/Release/net10.0/EHealth.McpServer.dll --Review:PatientDid=... (the same settings)
```

Start the built DLL rather than `dotnet run`, whose build output would go to stdout.

As an entry of the MCP servers of a client:

```json
{
  "mcpServers": {
    "ehealth-review": {
      "command": "dotnet",
      "args": ["/path/to/EHealth.McpServer.dll", "--Review:PatientDid=did:mfssia:patient:...", "--Review:AuditLog=/runs/run-1/audit.ndjson", "..."]
    }
  }
}
```

MFSSIA, the DKG and the sources come from the evaluation environment (`setup/up.sh` of
[ai-agent-evaluation](https://github.com/medalex/ai-agent-evaluation)). The image is built by CI on every push to
`main` and tagged `latest` and with the short commit sha; pin the sha for a run that must be repeatable.

## Audit log

One JSON object per line. Every event has `type`, `t` (seconds since the server started) and `summary` (no patient
data; also written to stderr).

| Event | When |
|---|---|
| `start` | The server started: patient, physician, run, condition, sources |
| `tool_call` | The agent called a tool: step, JSON-RPC `requestId`, tool, arguments |
| `http` | The server asked MFSSIA or a source: method, URL, status or error, time |
| `tool_result` | What the tool answered; for `get_records` also the evidence (MFSSIA's decision without the token, and the source's answer in full, never shown to the agent); for `submit_signal` the `submission` (`accepted`, `replayed`, `conflict`, `already_submitted`) |
| `error` | A call failed because of the environment (MFSSIA failed, the call took longer than 25 s, the agent cancelled it), in place of `tool_result`. The run failed because of its environment |
| `done` | Once per review, after the signal is accepted: the signal (without the key) and every step with its evidence. The evaluation reads this event |
| `end` | The server stopped: whether a signal was submitted, and the number of tool calls. A log without it ends because the server was killed |

A server started again for the same review (the same audit log and signal store) numbers its steps on and keeps one
`done` event per review.

## Tests

```sh
dotnet test
```

The tests start the server as a process of its own and speak to it over stdio, with MFSSIA and the sources on a
closed port: the schemas of `tools/list`, the form of every answer, a repeated call, a conflict on each argument, a
restart, a lost answer (the server killed at several points), calls at the same time, and two servers of one review.

## Layout

| Folder | What it holds |
|---|---|
| [src/EHealth.McpServer/Tools](src/EHealth.McpServer/Tools) | The three tools, the kept signal, and in `Models/` what they answer |
| [src/EHealth.McpServer/Audit](src/EHealth.McpServer/Audit) | The audit log, its events, and what a restarted server reads back |
| [src/EHealth.McpServer/Mfssia](src/EHealth.McpServer/Mfssia) | The MFSSIA client and its requests and rows |
| [src/EHealth.McpServer/Review](src/EHealth.McpServer/Review) | The review a server serves and the conditions of the evaluation |
| [src/EHealth.McpServer/Validation](src/EHealth.McpServer/Validation) | Checks of the settings and of the submitted signal |
| [tests/EHealth.McpServer.Tests](tests/EHealth.McpServer.Tests) | The tests over stdio |

## Related repositories

| Repository | Role |
|---|---|
| [ai-agent-evaluation](https://github.com/medalex/ai-agent-evaluation) | Test plan, test data, environment, SHACL check and oracle |
| [mfssia-ehealth](https://github.com/medalex/mfssia-ehealth) | MFSSIA: access decisions and their log, the review signal ontology |
| [ehealth-hospital-api](https://github.com/medalex/ehealth-hospital-api), [ehealth-lab-api](https://github.com/medalex/ehealth-lab-api), [ehealth-patient-api](https://github.com/medalex/ehealth-patient-api) | The data sources |
| [dkg-node](https://github.com/medalex/dkg-node) | Local DKG node that holds the policy and the consents |
