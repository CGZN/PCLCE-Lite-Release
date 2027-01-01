using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Utils.Validate;

namespace PCL.Core.Test.Validate;

// 验证器规则只在构造时构建一次，连续校验不得累积重复错误消息；
// 构造后修改属性仍应影响校验结果。
[TestClass]
public class ValidatorRuleRebuildTest
{
    [TestMethod]
    public void TestRepeatedValidateDoesNotDuplicateErrors()
    {
        var validator = new IntValidator(100, 0);

        var first = validator.Validate("114514");
        var second = validator.Validate("114514");
        var third = validator.Validate("114514");

        Assert.IsFalse(first.IsValid);
        Assert.IsTrue(first.Errors.Count > 0);
        Assert.AreEqual(first.Errors.Count, second.Errors.Count);
        Assert.AreEqual(first.Errors.Count, third.Errors.Count);
    }

    [TestMethod]
    public void TestRepeatedValidateDoesNotDuplicateErrorsOnOtherValidators()
    {
        var intValidator = new IntValidator(100, 0);
        var lengthValidator = new StringLengthValidator(0, 30);
        var blacklistValidator = new BlacklistValidator(["洛天依"]);
        var urlValidator = new HttpValidator();

        Assert.AreEqual(1, intValidator.Validate("114514").Errors.Count);
        Assert.AreEqual(1, intValidator.Validate("114514").Errors.Count);

        var longText =
            "我是初音未来 这才是洛天依 擦亮你的眼睛 别傻傻分不清 我是初音未来 这才是洛天依 你们抓洛天依关我什么事情";
        var lengthErrors = lengthValidator.Validate(longText).Errors.Count;
        Assert.IsTrue(lengthErrors > 0);
        Assert.AreEqual(lengthErrors, lengthValidator.Validate(longText).Errors.Count);

        Assert.AreEqual(1, blacklistValidator.Validate("关注洛天依谢谢喵").Errors.Count);
        Assert.AreEqual(1, blacklistValidator.Validate("关注洛天依谢谢喵").Errors.Count);

        Assert.AreEqual(1, urlValidator.Validate("not a url").Errors.Count);
        Assert.AreEqual(1, urlValidator.Validate("not a url").Errors.Count);
    }

    [TestMethod]
    public void TestMaxChangeAfterConstructionStillAffectsResult()
    {
        var validator = new IntValidator(100, 0);
        Assert.IsFalse(validator.Validate("200").IsValid);

        validator.Max = 1000;
        Assert.IsTrue(validator.Validate("200").IsValid);

        var lengthValidator = new StringLengthValidator(0, 30);
        Assert.IsTrue(lengthValidator.Validate("abc").IsValid);

        lengthValidator.Max = 2;
        Assert.IsFalse(lengthValidator.Validate("abc").IsValid);
    }

    [TestMethod]
    public void TestBlacklistChangeAfterConstructionStillAffectsResult()
    {
        var validator = new BlacklistValidator(["洛天依"]);
        Assert.IsFalse(validator.Validate("关注洛天依谢谢喵").IsValid);

        validator.Blacklist = ["初音未来"];
        Assert.IsTrue(validator.Validate("关注洛天依谢谢喵").IsValid);
        Assert.IsFalse(validator.Validate("关注初音未来谢谢喵").IsValid);
    }

    [TestMethod]
    public void TestAllowsNullOrEmptyChangeAfterConstructionStillAffectsResult()
    {
        var validator = new HttpValidator();
        Assert.IsFalse(validator.Validate("").IsValid);

        validator.AllowsNullOrEmpty = true;
        Assert.IsTrue(validator.Validate("").IsValid);
    }

    [TestMethod]
    public void TestParentFolderChangeAfterConstructionStillAffectsResult()
    {
        var validator = new FileNameValidator();
        Assert.IsTrue(validator.Validate("explorer.exe").IsValid);

        validator.ParentFolder = "C:\\Windows";
        Assert.IsFalse(validator.Validate("explorer.exe").IsValid);
    }
}
