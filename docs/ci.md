# Continuous integration

The workflow is `.github/workflows/ci.yml`. It runs on every push and pull request.

## Jobs

| Job | Runs | Purpose |
|---|---|---|
| `build-and-test` | restore, build with warnings as errors, unit tests and all tests that need no database | fast feedback |
| `mysql` | the same build, then the database tests against a MySQL 8.4 service container, after installing the schema into a throwaway database and running `check-kamael` | proves the schema installs and the database tests pass on MySQL |
| `trainer` | disabled (`if: false`) | reserved for milestone M10, when the Python trainer runs against the server |

The SDK comes from `global.json`, so local and CI builds use the same version.

## Status

Not yet verified on GitHub. The repository has not been pushed to a remote during M0, so the workflow has
never run. Its first run is the test. Two things are known to need attention:

- The MySQL 8.4 job is the first run of the schema on MySQL 8. Local tests ran on MariaDB 10.4.32 only.
- The `trainer` job is disabled until M10. It will need the reference repository's `rl/python` checkout,
  which means a token secret; that is decided with M10.

## Running the same steps locally

```
dotnet build L2.sln -warnaserror
dotnet test L2.sln
L2_TEST_MYSQL="Server=127.0.0.1;Port=3306;User ID=root;Password=" dotnet test L2.sln
```

With `L2_TEST_MYSQL` unset, the database tests report as skipped with the reason, not as passed.
