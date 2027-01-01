// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Shared.Contractor;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.Contractor;

[UsedImplicitly]
public sealed class ContractorHubBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ContractorHubWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ContractorHubWindow>();
        _window.OnAccept += (id, difficulty) => SendMessage(new ContractorHubAcceptMessage(id, difficulty));
        _window.OnAbandon += id => SendMessage(new ContractorHubAbandonMessage(id));
        _window.OnExtract += () => SendMessage(new ContractorHubExtractMessage());
        _window.OnClaim += () => SendMessage(new ContractorHubClaimMessage());

        // Has to be predicted: a regular message is handled before the input that opens the interface and gets dropped.
        SendPredictedMessage(new ContractorHubRequestUpdateMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        switch (message)
        {
            case ContractorHubUpdateMessage update:
                _window?.UpdateContracts(update);
                break;
            case ContractorHubUnavailableMessage:
                _window?.ShowNotice(Loc.GetString("contractor-hub-ui-access-denied"));
                break;
        }
    }
}
