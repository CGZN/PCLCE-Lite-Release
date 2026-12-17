namespace PCL;

internal sealed class CrashAnalysisResult
{
    private readonly List<CrashFinding> _findings = [];

    public IReadOnlyList<CrashFinding> Findings => _findings;

    public bool HasFinding => _findings.Count > 0;

    public bool Any => HasFinding;

    public void Add(CrashFinding finding)
    {
        var existing = _findings.FirstOrDefault(item => item.Cause == finding.Cause);
        if (existing is null)
        {
            _findings.Add(finding);
            return;
        }

        foreach (var evidence in finding.Evidence)
            existing.AddEvidence(evidence);

        existing.ShouldStop |= finding.ShouldStop;
    }
}
