using System.Collections.Generic;

namespace PCL.Core.App.Configuration;

public class ConfigEventRegistry(
    IEnumerable<IConfigScope> scope,
    ConfigEventHandler handler,
    ConfigEvent trigger = ConfigEvent.Changed,
    bool isPreview = false)
{
    public IEnumerable<IConfigScope> Scopes => scope;

    public ConfigEventRegistry(
        IConfigScope scope,
        ConfigEventHandler handler,
        ConfigEvent trigger = ConfigEvent.Changed,
        bool isPreview = false
    ) : this([scope], handler, trigger, isPreview) { }

    public ConfigObserver ToObserver() => new(trigger, handler, isPreview);
}
