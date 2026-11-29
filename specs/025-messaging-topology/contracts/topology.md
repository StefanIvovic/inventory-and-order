# Contract: topology file, topology step and drift check

## File: `deploy/infra/rabbitmq/topology.json`

- **Format**: RabbitMQ's per-vhost definitions format, with only `exchanges`, `queues` and `bindings`. Each entry uses the same fields as `rabbitmqadmin definitions export_from_vhost`, and its `arguments` must equal what Wolverine declares ([data-model.md](../data-model.md), research R6).
- **Adding a publisher**: add its `<service>.events` exchange.
- **Adding a consumer**: add its service queue and one binding per identity it handles.

## Compose service: `rabbitmq-topology` (in `deploy/infra/compose.yaml`)

| Setting | Value |
|---|---|
| Image | `${RABBITMQ_IMAGE}` |
| Profile | `infra` |
| Depends on | `rabbitmq: service_healthy` |
| Restart | `"no"` |
| Mount | `./rabbitmq/topology.json` read-only at `/topology/topology.json` |
| Environment | `RABBITMQADMIN_USERNAME: ${RABBITMQ_USER}`, `RABBITMQADMIN_PASSWORD: ${RABBITMQ_PASSWORD}` |
| Command | retries `rabbitmqadmin --host rabbitmq --non-interactive definitions import_into_vhost --file /topology/topology.json` every 2 seconds, for up to 60 seconds; exits 0 on the first success and non-zero after the last failure |

**Who waits for it**: every service that uses the broker (`identity-api`, `product-api`) adds `rabbitmq-topology: condition: service_completed_successfully` to its `depends_on`.

**End-to-end stack**: `tests/e2e/compose.e2e.yaml` needs no override. The step writes nothing to disk, and the broker data is already on tmpfs.

## Script: `scripts/check-topology.ps1`

- **Parameters**: `-Project <compose project>` (default: the dev project) and `-File <path>` (default: the topology file).
- **Export**: it exports the broker's definitions from inside the project's `rabbitmq` container.
- **Compare**: it compares the file with the broker for exchanges, queues (name, type, durability, arguments) and bindings (source, destination, key).
- **Ignore**: the objects listed in research R7.
- **Output**:
  - on success: "Topology matches", exit 0;
  - otherwise: each difference listed as `missing on broker` or `not in topology.json`, then exit 1.
- **Where it runs**:
  - the `deploy` workflow's smoke job, after `dev.ps1 up -Profile infra,apps`;
  - `scripts/e2e.ps1`, after the stack is up and before Playwright, using project `e2e-test`.
