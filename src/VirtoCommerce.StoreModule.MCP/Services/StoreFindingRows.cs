using System;
using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.MCP.Core.Extensions;
using VirtoCommerce.MCP.Core.Models;
using VirtoCommerce.StoreModule.Core.MCP.StoreSetup;
using VirtoCommerce.StoreModule.MCP.Models;

namespace VirtoCommerce.StoreModule.MCP.Services;

// The parts' findings as the tools return them (StoreFinding), by the setup service's parts and its rule for going live.
public class StoreFindingRows(IStoreSetupService setupService)
{
    // The findings as rows, most severe first.
    // inCreate: before a create the store does not exist, so the fix of a part that takes a section sends it in the same
    // create call.
    public virtual IList<StoreFinding> CreateList(IEnumerable<McpFinding> findings, string backOfficeLink, bool inCreate = false)
    {
        var sectionParts = setupService.GetParts().OfType<IStoreSetupSection>().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return findings
            .OrderBySeverity()
            .Select(x => Create(x, sectionParts.Contains(x.Category), setupService.BlocksGoLive(x), backOfficeLink, inCreate))
            .ToList();
    }

    // The fix names the tool when the part takes a section, and the back-office screen with its link when there is one.
    public virtual StoreFinding Create(McpFinding finding, bool partTakesSection, bool blocksGoLive, string backOfficeLink, bool inCreate = false)
    {
        ArgumentNullException.ThrowIfNull(finding);

        var row = finding.CopyAs<StoreFinding>();
        row.Fix = GetFix(finding, partTakesSection, backOfficeLink, inCreate);
        row.BlocksGoLive = blocksGoLive;

        return row;
    }

    // The finding's own fix, the tool that fixes it when its part takes a section, and the back-office screen
    // (McpFinding.GetFix: a finding only a person can fix, such as an empty secret, names no tool).
    protected virtual string GetFix(McpFinding finding, bool partTakesSection, string backOfficeLink, bool inCreate)
    {
        if (!partTakesSection)
        {
            return finding.GetFix(null, backOfficeLink);
        }

        var toolFix = inCreate
            ? $"Send the '{finding.Category}' section in the same create_configured_store call."
            : $"Tool: apply_store_setup with the '{finding.Category}' section.";

        return finding.GetFix(toolFix, backOfficeLink);
    }
}
