using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.App.Localization;
using PCL.UI.Bridges;
using PCL.UI.Dialogs;

namespace PCL.Core.Test.UI;

[TestClass]
public class DownloadInteractionBridgeTest
{
    [TestMethod]
    public void UpdateHintDownloadButtonIsFirst()
    {
        var request = DownloadInteractionBridge.BuildClientUpdateHintRequest("msg", true, () => { });

        Assert.AreEqual(3, request.Buttons.Length);
        Assert.AreEqual(Lang.Text("Common.Action.Download"), request.Buttons[0].Text);
    }

    [TestMethod]
    public void UpdateHintEscapeTriggersCancelWithoutSideEffect()
    {
        var request = DownloadInteractionBridge.BuildClientUpdateHintRequest("msg", true, () => { });

        var escapeButton = MyMsgDialogBase.ResolveEscapeButtonIndex(thirdVisible: true, secondVisible: true);
        Assert.AreEqual(3, escapeButton);
        Assert.AreEqual(Lang.Text("Common.Action.Cancel"), request.Buttons[escapeButton - 1].Text);
        Assert.IsNull(request.Buttons[escapeButton - 1].OnClick);
    }

    [TestMethod]
    public void UpdateHintEscapeTriggersCancelWithoutUpdateLogButton()
    {
        var request = DownloadInteractionBridge.BuildClientUpdateHintRequest("msg", false, () => { });

        Assert.AreEqual(2, request.Buttons.Length);
        var escapeButton = MyMsgDialogBase.ResolveEscapeButtonIndex(thirdVisible: false, secondVisible: true);
        Assert.AreEqual(2, escapeButton);
        Assert.AreEqual(Lang.Text("Common.Action.Cancel"), request.Buttons[escapeButton - 1].Text);
        Assert.IsNull(request.Buttons[escapeButton - 1].OnClick);
    }

    [TestMethod]
    public void UpdateHintUpdateLogActionOnMiddleButton()
    {
        var opened = false;
        var request = DownloadInteractionBridge.BuildClientUpdateHintRequest("msg", true, () => opened = true);

        Assert.IsNotNull(request.Buttons[1].OnClick);
        Assert.IsNull(request.Buttons[0].OnClick);
        Assert.IsNull(request.Buttons[2].OnClick);
        request.Buttons[1].OnClick!();
        Assert.IsTrue(opened);
    }

    [TestMethod]
    public void EscapeButtonIndexPrefersLastVisibleButton()
    {
        Assert.AreEqual(3, MyMsgDialogBase.ResolveEscapeButtonIndex(true, true));
        Assert.AreEqual(3, MyMsgDialogBase.ResolveEscapeButtonIndex(true, false));
        Assert.AreEqual(2, MyMsgDialogBase.ResolveEscapeButtonIndex(false, true));
        Assert.AreEqual(1, MyMsgDialogBase.ResolveEscapeButtonIndex(false, false));
    }
}
