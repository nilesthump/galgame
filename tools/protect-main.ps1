#requires -Version 7.2
# Read only by default. -Apply adds missing rulesets and never edits existing ones.
param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repo = 'nilesthump/galgame'
$api = "repos/$repo"
$ref = 'refs/heads/main'
$headers = @('--hostname', 'github.com', '-H', 'Accept: application/vnd.github+json')

function Read-Api([string]$Path) {
    $json = gh api @headers $Path
    if ($LASTEXITCODE) { throw "Cannot read $Path." }
    $json | ConvertFrom-Json
}

$metadata = Read-Api $api
if ($metadata.full_name -ne $repo -or $metadata.owner.type -ne 'User' -or
    $metadata.visibility -ne 'public' -or !$metadata.permissions.admin -or
    (Read-Api 'user').id -ne $metadata.owner.id) {
    throw "Expected the owner account and public personal repository $repo."
}
[void](Read-Api "$api/branches/main")

# Classic protection has its own API. Only a positive 'not protected' response is safe.
$classic = gh api @headers "$api/branches/main/protection" 2>&1 | Out-String
if (!$LASTEXITCODE -or $classic -notmatch 'Branch not protected' -or $classic -notmatch '404') {
    throw 'Classic protection exists or could not be ruled out. Review main in Settings > Branches.'
}

# Separate rulesets prevent the owner exception from also allowing history rewrites.
$integrity = 'AfterHours main history'
$gate = 'AfterHours main PR'
$plans = @(
    @{
        name = $integrity
        bypass_actors = @()
        rules = @(@{ type = 'non_fast_forward' }, @{ type = 'deletion' })
    },
    @{
        name = $gate
        bypass_actors = @(@{ actor_type = 'RepositoryRole'; actor_id = 5; bypass_mode = 'always' })
        rules = @(
            @{ type = 'pull_request'; parameters = @{
                required_approving_review_count = 0
                dismiss_stale_reviews_on_push = $false
                require_code_owner_review = $false
                require_last_push_approval = $false
                required_review_thread_resolution = $false
            } },
            @{ type = 'required_status_checks'; parameters = @{
                strict_required_status_checks_policy = $false
                required_status_checks = @(@{ context = 'verify-windows'; integration_id = 15368 })
            } }
        )
    }
)
foreach ($plan in $plans) {
    $plan.target = 'branch'
    $plan.enforcement = 'active'
    $plan.conditions = @{ ref_name = @{ include = @($ref); exclude = @() } }
}

function Assert-Plan($Plan, $Current) {
    $refs = $Current.conditions.ref_name
    $actors = $Current.bypass_actors
    if ($Current.source -ne $repo -or $Current.target -ne 'branch' -or $Current.enforcement -ne 'active' -or
        $refs.include.Count -ne 1 -or $refs.include[0] -cne $ref -or $refs.exclude.Count -or
        $null -eq $actors -or $actors.Count -ne $Plan.bypass_actors.Count -or
        (Compare-Object $Plan.rules.type $Current.rules.type)) {
        throw "Unexpected configuration for $($Plan.name). Review the existing ruleset."
    }
    if ($Plan.name -eq $gate) {
        $pr = ($Current.rules | Where-Object type -eq 'pull_request').parameters
        $status = ($Current.rules | Where-Object type -eq 'required_status_checks').parameters
        $checks = $status.required_status_checks
        if ($actors[0].actor_type -ne 'RepositoryRole' -or $actors[0].actor_id -ne 5 -or
            $actors[0].bypass_mode -ne 'always' -or $pr.required_approving_review_count -ne 0 -or
            $pr.require_code_owner_review -or $pr.require_last_push_approval -or $pr.required_reviewers.Count -or
            $pr.required_review_thread_resolution -or $status.strict_required_status_checks_policy -or
            $checks.Count -ne 1 -or $checks[0].context -cne 'verify-windows' -or $checks[0].integration_id -ne 15368) {
            throw 'Unexpected approval, bypass or CI configuration. Review the existing ruleset.'
        }
    }
}

function Get-MissingPlans {
    $all = @(Read-Api "$api/rulesets?per_page=100")
    $active = @(Read-Api "$api/rules/branches/main?per_page=100")
    if ($all.Count -ge 100 -or $active.Count -ge 100) { throw 'Too many rules to check in a single page.' }
    $managed = @($all | Where-Object { $_.name -in $plans.name })
    if ($active | Where-Object { $_.ruleset_id -notin $managed.id }) {
        throw 'Another active ruleset applies to main. Review it before continuing.'
    }
    foreach ($plan in $plans) {
        $match = @($managed | Where-Object name -eq $plan.name)
        if (!$match.Count) { $plan; continue }
        if ($match.Count -ne 1) { throw "Duplicate ruleset name $($plan.name)." }
        $id = $match[0].id
        Assert-Plan $plan (Read-Api "$api/rulesets/$id")
        $applied = @($active | Where-Object ruleset_id -eq $id)
        if ($applied.Count -ne $plan.rules.Count -or (Compare-Object $plan.rules.type $applied.type)) {
            throw "Ruleset $id is not fully active on main. Recheck before proceeding."
        }
    }
}

$missing = @(Get-MissingPlans)
if ($missing.Count -and !$Apply) { throw "Missing: $($missing.name -join ', '). Run with -Apply to create." }
foreach ($plan in $missing) {
    Write-Host "Creating $($plan.name) on $repo."
    $plan | ConvertTo-Json -Depth 12 | gh api @headers "$api/rulesets" --method POST --input - --silent
    if ($LASTEXITCODE) { throw 'Creation failed. Recheck the current settings before retrying.' }
}
if ($missing.Count -and @(Get-MissingPlans).Count) { throw 'The new rules are not yet visible. Recheck.' }
Write-Host "Verified $repo main: no force push or deletion; PR and verify-windows required except for the owner."
