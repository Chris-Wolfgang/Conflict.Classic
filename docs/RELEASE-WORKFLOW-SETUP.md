# Release Workflow Setup Guide

This guide explains what `release.yaml` does in this repository and the one-time setup it needs.

## Overview

The workflow runs when you **publish a GitHub Release**. It:
- ✅ Tests all target frameworks per test project on Windows
- ✅ Enforces the 95% code coverage threshold
- ✅ Publishes the versioned documentation to GitHub Pages
- ✅ Publishes the playable game to `https://chris-wolfgang.github.io/Conflict.Classic/play/`

The game is not published as a NuGet package: no project under `src/` is packable. The workflow is shared with the package repositories, so it still has the packaging jobs. `pack-and-validate` finds no package, and `publish-nuget` and `update-release-artifacts` are skipped. No `NUGET_API_KEY` secret is needed.

## Required Configuration

Complete the following one-time setup so that the workflow can publish releases:

### Serve GitHub Pages from `gh-pages`

**Location:** Settings → Pages → Build and deployment

- **Source:** Deploy from a branch
- **Branch:** `gh-pages`, folder `/ (root)`

**What this does:** Serves what the workflow pushes: the documentation at the root and in `versions/`, the game in `play/`, and the benchmark chart in `dev/`.

### Verify Branch Protection Rules

**Location:** Settings → Branches → main (or Settings → Rules → Rulesets)

> **Note:** Repos created from `repo-template` ship with `scripts/Setup-BranchRuleset.ps1`, which configures branch protection interactively (option `[1]` for single-developer mode, `[2]` for multi-developer mode). The script may not be present in older repos — if it is missing, configure the equivalent settings manually using the checklist below.

Ensure the following settings are enabled:

- ✅ **Require a pull request before merging**
  - **Single developer repos:** 0 approvals (default)
  - **Multi-developer repos:** 1+ approvals (recommended)
- ✅ **Require status checks to pass before merging**
  - Required checks should include the following status check contexts:
    - "Stage 1: Linux Tests (.NET 5.0-10.0) + Coverage Gate"
    - "Stage 2: Windows Tests (.NET 5.0-10.0, Framework 4.6.2-4.8.1)"
    - "Stage 3: macOS Tests (.NET 6.0-10.0)"
    - "Security Scan (DevSkim)"
    - "Security Scan (CodeQL)"
- ✅ **Require branches to be up to date before merging**
- ✅ **Require conversation resolution before merging**
- ✅ **Do not allow bypassing the above settings** (recommended, even for admins)
- ✅ **Restrict deletions**
- ✅ **Require linear history** (optional but recommended)

**What this does:** Ensures all code merged to `main` has passed comprehensive validation, preventing broken releases.

## Testing the Release Workflow

After completing the setup, test the workflow by creating a GitHub Release:

1. Go to your repository's **Releases** page
2. Click **"Draft a new release"**
3. Choose or create a tag (e.g., `v0.0.1-test`)
4. Add a title and description (optional for a test)
5. Check **"Set as a pre-release"** for test releases
6. Click **"Publish release"**

The workflow triggers automatically when the release is published.

### Expected Workflow Behavior

1. **Job 1: validate-release** (3-10 minutes)
   - Runs all framework tests with coverage
   - Enforces 95% coverage threshold
   - Uploads coverage report
   - ✅ Auto-passes if tests succeed

2. **Job 2: pack-and-validate**
   - Builds, and finds nothing to pack
   - `publish-nuget` and `update-release-artifacts` are skipped as a result

3. **Job 3: trigger-docs**
   - Builds the documentation and pushes it to `gh-pages`, leaving `play/` and `dev/` alone

4. **Job 4: build-game**
   - Publishes the Blazor app, with `<base href>` set to the folder it is served from

5. **Job 5: deploy-game** (after `trigger-docs` and `build-game`)
   - Replaces `play/` on `gh-pages` and touches nothing else there

### Monitoring the Workflow

- **Actions Tab:** Shows workflow progress in real-time
- **Artifacts:** Each job uploads artifacts (coverage reports, the game)
- **The game:** Open `https://chris-wolfgang.github.io/Conflict.Classic/play/` and start a mission

## Troubleshooting

### The Game Stays on "Loading..."

**Problem:** The page opens, but the game never starts.

**Solution:** Open the browser's developer tools and look at the failed requests.
- 404 under `_framework/`: `.nojekyll` is missing from the root of `gh-pages`, or `<base href>` in `play/index.html` does not name the folder the game is served from
- Integrity errors: the files on `gh-pages` differ from what was built. Check that `play/.gitattributes` is there

### Tests Fail on Specific Framework

**Problem:** Tests pass on some frameworks but fail on others (e.g., net462).

**Solution:**
1. Check the test logs for framework-specific issues
2. Fix compatibility issues in your code
3. Test locally: `dotnet test --framework net462`
4. Push fix, then re-publish the release (or re-run the workflow from the Actions tab)

### Coverage Below 95% Threshold

**Problem:** Workflow fails at coverage validation step.

**Solution:**
1. Review `CoverageReport/Summary.txt` artifact
2. Add tests for uncovered code paths
3. Ensure tests run on all frameworks
4. Push fix, then re-publish the release (or re-run the workflow from the Actions tab)

## Production Release Checklist

Before creating a production GitHub Release (e.g., `v1.0.0`):

- [ ] All tests pass on all platforms (pr.yaml workflow)
- [ ] Code coverage meets 95% threshold
- [ ] Security scan shows no critical issues
- [ ] Version numbers updated in `.csproj` files
- [ ] `CHANGELOG.md` updated with release notes (if applicable)
- [ ] All PRs merged to `main` branch
- [ ] Local build succeeds: `dotnet build --configuration Release`
- [ ] Local tests pass: `dotnet test --configuration Release`

**Create a production release:**
1. Go to your repository's **Releases** page
2. Click **"Draft a new release"**
3. Choose or create the version tag (e.g., `v1.0.0`) targeting `main`
4. Add a title and release notes
5. Click **"Publish release"**

**After workflow completes:**
- [ ] Open the game and play a turn
- [ ] Check that the documentation site lists the new version
- [ ] Announce release (if applicable)

## Workflow Architecture

```
validate-release
├── pack-and-validate ── verify-docs-build      (nothing to pack; publish-nuget and
│                                                update-release-artifacts are skipped)
├── trigger-docs ──┐
└── build-game ────┴── deploy-game
```

`deploy-game` waits for `trigger-docs` because both push to `gh-pages`.

## Support

If you encounter issues not covered in this guide:

1. Check the [Actions tab](../../actions) for detailed logs
2. Review artifacts uploaded by failed jobs
3. Consult the [GitHub Actions documentation](https://docs.github.com/en/actions)
4. Open an issue in this repository with:
   - Workflow run URL
   - Error message and logs
   - Steps to reproduce
