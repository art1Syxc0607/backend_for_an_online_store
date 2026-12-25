using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.User;


public class PromoteToAdminHandler : IRequestHandler<PromoteToAdminCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly ILogger<PromoteToAdminHandler> _logger;
    private readonly IUnitOfWork _unitOfWork;

    public PromoteToAdminHandler(IUserRepository userRepository, 
        ILogger<PromoteToAdminHandler> logger,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _logger = logger;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(PromoteToAdminCommand request, CancellationToken ct)
    {
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _userRepository.LockRoleChangesAsync(ct);
            var user = await _userRepository.GetByIdAsync(request.UserId, ct);
            if (user == null)
                throw new NotFoundException("User not found");

            var admin = await _userRepository.GetByIdAsync(request.AdminId, ct);
            if (admin?.Role != Domain.Enums.UserRole.Admin || !admin.IsActive)
                throw new ForbiddenException("An active administrator is required");

            // ✅ Нельзя повысить самого себя
            if (user.Id == admin.Id)
                throw new DomainException("Already an admin.");

            var oldRole = user.Role;
            user.PromoteToAdmin();
            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
            _logger.LogInformation("Admin {AdminId} changed role of user {UserId} from {OldRole} to {NewRole}",
                admin.Id, user.Id, oldRole, user.Role);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}
