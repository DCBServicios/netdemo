namespace MasterNet.Application.Interfaces;

public interface IUserAccessor
{
    string GetUserId();

    string GetUsername();

    string GetEmail();
}