// File: services/auth-service/AuthService.Application/Features/Admin/Commands/LoginAdminHandler.cs

// File: services/auth-service/AuthService.Application/Features/Admin/Commands/LoginAdminHandler.cs

using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;
using AuthService.Application.DTOs.Responses;
using AuthService.Domain.Enums;
using AuthService.Domain.Interfaces;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Application.Interfaces.Security;
using AuthService.Application.Common;
using AdminEntity = AuthService.Domain.Entities.Admin;

namespace AuthService.Application.Features.Admin.Commands;

public sealed class LoginAdminHandler : IRequestHandler<LoginAdminCommand, AdminLoginResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtGenerator _jwtGenerator;
    private readonly IOutboxRepository _outboxRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILoginLockoutService _lockoutService;
    private readonly string _dummyPasswordHash;

    public LoginAdminHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        IJwtGenerator jwtGenerator,
        IOutboxRepository outboxRepository,
        IUnitOfWork unitOfWork,
        ILoginLockoutService lockoutService)
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _jwtGenerator = jwtGenerator;
        _outboxRepository = outboxRepository;
        _unitOfWork = unitOfWork;
        _lockoutService = lockoutService;
        // Pre-compute a valid BCrypt hash once so unknown-user logins perform a
        // real verification and do not leak account existence via timing.
        _dummyPasswordHash = passwordHasher.HashPassword(Guid.NewGuid().ToString("N"));
    }

    public async Task<AdminLoginResponse> Handle(
        LoginAdminCommand request,
        CancellationToken cancellationToken)
    {
        // Per-account lockout: complements IP rate limiting against distributed
        // credential stuffing. Keyed on the normalized username/email.
        var lockoutKey = request.Username.Trim().ToLowerInvariant();
        if (await _lockoutService.IsLockedAsync(lockoutKey))
        {
            return AdminLoginResponse.CreateFailure("Account temporarily locked due to too many failed attempts. Try again later.");
        }

        AdminEntity? admin = null;

        if (request.Username.Contains("@"))
            admin = await _adminRepository.GetByEmailAsync(request.Username);
        else
            admin = await _adminRepository.GetByUsernameAsync(request.Username);

        // ====================================================================
        // SECURITY PATHWAY A: ACCOUNT DELETED
        // ====================================================================
        if (admin != null && admin.IsDeleted)
        {
            var failedDeletedPayload = new
            {
                username = request.Username,
                reason = "account_deleted",
                clientIp = request.ClientIp,
                userAgent = request.UserAgent,
                severity = "Medium"
            };

            // 📬 Single Outbox Entry: Event will be polled by notification-service
            await OutboxHelper.AddToOutboxAsync(
                _outboxRepository,
                eventType: "security.failed_login",
                routingKey: "security.failed_login",
                payload: failedDeletedPayload,
                userId: admin.Id.ToString(),
                userType: "admin");

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return AdminLoginResponse.CreateFailure("Account has been deleted. Please restore your account first.");
        }

        // ====================================================================
        // SECURITY PATHWAY B: ACCOUNT DEACTIVATED
        // ====================================================================
        if (admin != null && admin.Status == AccountStatus.Deactivated)
        {
            var failedDeactivatedPayload = new
            {
                username = request.Username,
                reason = "account_deactivated",
                clientIp = request.ClientIp,
                userAgent = request.UserAgent,
                severity = "Medium"
            };

            // 📬 Single Outbox Entry: Event will be polled by notification-service
            await OutboxHelper.AddToOutboxAsync(
                _outboxRepository,
                eventType: "security.failed_login",
                routingKey: "security.failed_login",
                payload: failedDeactivatedPayload,
                userId: admin.Id.ToString(),
                userType: "admin");

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return AdminLoginResponse.CreateFailure("Account is deactivated. Contact support.");
        }

        // ====================================================================
        // SECURITY PATHWAY C: INVALID CREDENTIALS
        // ====================================================================
        // Perform a dummy BCrypt verification when the user is unknown so response
        // timing does not reveal whether the account exists (user enumeration).
        if (admin == null)
        {
            _passwordHasher.VerifyPassword(request.Password, _dummyPasswordHash);
        }

        if (admin == null || !_passwordHasher.VerifyPassword(request.Password, admin.PasswordHash))
        {
            await _lockoutService.RecordFailureAsync(lockoutKey);

            var invalidCredentialsPayload = new
            {
                username = request.Username,
                reason = admin == null ? "user_not_found" : "invalid_password",
                clientIp = request.ClientIp,
                userAgent = request.UserAgent,
                severity = "Medium"
            };

            // 📬 Single Outbox Entry: Event will be polled by notification-service
            await OutboxHelper.AddToOutboxAsync(
                _outboxRepository,
                eventType: "security.failed_login",
                routingKey: "security.failed_login",
                payload: invalidCredentialsPayload,
                userId: admin?.Id.ToString(),
                userType: "admin");

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return AdminLoginResponse.CreateFailure("Invalid username/email or password");
        }

        // ====================================================================
        // SUCCESS PATHWAY - Single outbox entry for pull-based architecture
        // ====================================================================
        await _lockoutService.ResetAsync(lockoutKey);

        admin.RecordLogin();
        _adminRepository.Update(admin);

        // 🧠 Realignment Fixes Applied: Added userId, renamed to displayName, stripped avatarUrl
        var loginPayload = new
        {
            userId = admin.Id.ToString(),
            email = admin.Email,
            displayName = admin.Username,
            loginMethod = "password",
            loginTime = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            clientIp = request.ClientIp,
            userAgent = request.UserAgent
        };

        // 📬 Single Outbox Entry: Event will be polled by notification-service
        await OutboxHelper.AddToOutboxAsync(
            _outboxRepository,
            eventType: "admin.loggedin",
            routingKey: "admin.loggedin",
            payload: loginPayload,
            userId: admin.Id.ToString(),
            userType: "admin");

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var token = _jwtGenerator.GenerateAdminToken(admin);
        return AdminLoginResponse.CreateSuccess(token, admin.Id, admin.Username, admin.Email);
    }
}
