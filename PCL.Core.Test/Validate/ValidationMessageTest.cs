using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Utils.Validate;

namespace PCL.Core.Test.Validate;

[TestClass]
public sealed class ValidationMessageTest
{
    [TestMethod]
    public void InvalidInputsReturnNonEmptyMessages()
    {
        AssertNonEmpty(new BlacklistValidator(["test"]).Validate("test"));
        AssertNonEmpty(new FileNameValidator().Validate("?foo."));
        AssertNonEmpty(new FolderNameValidator().Validate("LPT4"));
        AssertNonEmpty(new FolderPathValidator().Validate(@"C:\CON\AUX"));
    }

    [TestMethod]
    public void ReusingValidatorsDoesNotDuplicateErrors()
    {
        AssertSingleFailureOnReuse(new BlacklistValidator(["test"]), "test");
        AssertSingleFailureOnReuse(new FileNameValidator(), "a?");
        AssertSingleFailureOnReuse(new FolderNameValidator(), "a?");
        AssertSingleFailureOnReuse(new FolderPathValidator(), @"C:\folder\a?");
        AssertSingleFailureOnReuse(new HttpAndUncValidator(), "x");
        AssertSingleFailureOnReuse(new HttpValidator(), "x");
        AssertSingleFailureOnReuse(new IntValidator(10), "11");
        AssertSingleFailureOnReuse(new RegexValidator("^a$"), "x");
        AssertSingleFailureOnReuse(new StringLengthValidator(1), "");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("readme.md")]
    [DataRow(@"C:\folder\CON")]
    [DataRow(@"C:\folder\test ")]
    [DataRow("abc!;d")]
    [DataRow("LPT2")]
    [DataRow("bad<|>.")]
    [DataRow("https://example.com")]
    [DataRow(@"\\server\share")]
    public void DownloadValidationKeepsFirstError(string input)
    {
        Assert.AreEqual(
            new FileNameValidator().Validate(input).Errors.FirstOrDefault()?.ErrorMessage,
            FileNameValidator.GetFirstError(input));
        Assert.AreEqual(
            new FolderPathValidator().Validate(input).Errors.FirstOrDefault()?.ErrorMessage,
            FolderPathValidator.GetFirstError(input));
        Assert.AreEqual(
            new HttpAndUncValidator().Validate(input).Errors.FirstOrDefault()?.ErrorMessage,
            HttpAndUncValidator.GetFirstError(input));
    }

    [TestMethod]
    [DataRow("关注洛天依谢谢喵")]
    [DataRow("关注初音未来谢谢喵")]
    public void BlacklistFirstErrorMatchesValidator(string input)
    {
        Assert.AreEqual(
            new BlacklistValidator(["洛天依"]).Validate(input).Errors.FirstOrDefault()?.ErrorMessage,
            BlacklistValidator.GetFirstError(input, ["洛天依"]));
    }

    [TestMethod]
    [DataRow("https://suki.ink")]
    [DataRow("-10")]
    [DataRow("米库打油")]
    public void HttpFirstErrorMatchesValidator(string input)
    {
        Assert.AreEqual(
            new HttpValidator().Validate(input).Errors.FirstOrDefault()?.ErrorMessage,
            HttpValidator.GetFirstError(input));
    }

    private static void AssertSingleFailureOnReuse(IValidator<string> validator, string input)
    {
        for (var i = 0; i < 3; i++)
            Assert.HasCount(1, validator.Validate(input).Errors, validator.GetType().Name);
    }

    private static void AssertNonEmpty(ValidationResult result)
    {
        Assert.IsFalse(result.IsValid);
        Assert.IsNotEmpty(result.Errors);
        Assert.IsTrue(
            result.Errors.All(error => !string.IsNullOrWhiteSpace(error.ErrorMessage)),
            "校验失败时必须提供非空错误消息");
    }
}
