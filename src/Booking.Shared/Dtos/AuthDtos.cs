namespace Booking.Shared.Dtos;

/// <summary>GET /api/auth/me 응답: 로그인한 사용자의 이메일과 역할 목록.</summary>
public sealed record MeDto(string Email, IReadOnlyList<string> Roles);

/// <summary>회원가입·로그인 요청 본문.</summary>
public sealed record CredentialsRequest(string Email, string Password);
