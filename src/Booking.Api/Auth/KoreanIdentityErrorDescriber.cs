using Microsoft.AspNetCore.Identity;

namespace Booking.Api.Auth;

/// <summary>Identity 오류 문구(회원가입 등)를 한국어로 바꾼다. Code는 기본값을 그대로 쓴다.</summary>
public class KoreanIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DuplicateUserName(string userName) =>
        Korean(base.DuplicateUserName(userName), "이미 가입된 이메일입니다.");

    public override IdentityError DuplicateEmail(string email) =>
        Korean(base.DuplicateEmail(email), "이미 가입된 이메일입니다.");

    public override IdentityError InvalidEmail(string? email) =>
        Korean(base.InvalidEmail(email), "이메일 형식이 올바르지 않습니다.");

    public override IdentityError InvalidUserName(string? userName) =>
        Korean(base.InvalidUserName(userName), "이메일 형식이 올바르지 않습니다.");

    public override IdentityError PasswordTooShort(int length) =>
        Korean(base.PasswordTooShort(length), $"비밀번호는 {length}자 이상이어야 합니다.");

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Korean(base.PasswordRequiresNonAlphanumeric(), "비밀번호에 특수문자를 1개 이상 넣어 주세요.");

    public override IdentityError PasswordRequiresDigit() =>
        Korean(base.PasswordRequiresDigit(), "비밀번호에 숫자를 1개 이상 넣어 주세요.");

    public override IdentityError PasswordRequiresUpper() =>
        Korean(base.PasswordRequiresUpper(), "비밀번호에 영문 대문자를 1개 이상 넣어 주세요.");

    public override IdentityError PasswordRequiresLower() =>
        Korean(base.PasswordRequiresLower(), "비밀번호에 영문 소문자를 1개 이상 넣어 주세요.");

    private static IdentityError Korean(IdentityError original, string description) =>
        new() { Code = original.Code, Description = description };
}
