using Application.Enums;
using Domain.Entities;
using Domain.Entities.Agent;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace Infrastructure.Extensions;

public static class QueryableExtensions
{
    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> source,
        bool condition,
        Expression<Func<T, bool>> predicate)
    {
        return condition ? source.Where(predicate) : source;
    }


    public static IOrderedQueryable<Product> ApplySorting(
        this IQueryable<Product> query, SortProductBy? sortBy,
        bool sortDesc = true, bool approvedReviewsOnly = false)
    {
        Expression<Func<Product, double>> averageRating = product => product.Reviews
            .Where(review => !approvedReviewsOnly || review.Status == ReviewStatus.Approved)
            .Average(review => (double?)review.Rating) ?? 0;
        Expression<Func<Product, int>> countOfReviews = product => product.Reviews
            .Count(review => !approvedReviewsOnly || review.Status == ReviewStatus.Approved);
        return (sortBy ?? SortProductBy.Name) switch
        {
            SortProductBy.Price => sortDesc
                ? query.OrderByDescending(p => p.Price)
                : query.OrderBy(p => p.Price),

            SortProductBy.Name => sortDesc
                ? query.OrderByDescending(p => p.Name)
                : query.OrderBy(p => p.Name),

            SortProductBy.AvailableQuantity => sortDesc
                ? query.OrderByDescending(p => p.StockQuantity - p.ReservedQuantity)
                : query.OrderBy(p => p.StockQuantity - p.ReservedQuantity),

            SortProductBy.Rating => sortDesc
                ? query.OrderByDescending(averageRating)
                : query.OrderBy(averageRating),
            SortProductBy.ReviewAmount => sortDesc
                ? query.OrderByDescending(countOfReviews)
                : query.OrderBy(countOfReviews),
            SortProductBy.PaymentAmount => sortDesc
                ? query.OrderByDescending(p => p.AmountOfPaid)
                : query.OrderBy(p => p.AmountOfPaid),

            _ => query.OrderBy(p => p.Name) // // Если ни одно не совпало (default)
        };
    }

    public static IQueryable<Order> ApplyOrderSorting(
       this IQueryable<Order> query,
       SortOrderBy? sortBy, bool sortDesc = true)
    {
        return (sortBy ?? SortOrderBy.DateOfCreation) switch
        {
            SortOrderBy.Status => sortDesc
                ? query.OrderByDescending(o => o.Status)
                : query.OrderBy(o => o.Status),

            SortOrderBy.UserId => sortDesc
                ? query.OrderByDescending(o => o.UserId)
                : query.OrderBy(o => o.UserId),

            SortOrderBy.DateOfCreation => sortDesc
                ? query.OrderByDescending(o => o.CreatedAt)
                : query.OrderBy(o => o.CreatedAt),

            SortOrderBy.Price => sortDesc
                ? query.OrderByDescending(o => o.TotalAmount)
                : query.OrderBy(o => o.TotalAmount),


            _ => query.OrderByDescending(p => p.CreatedAt) // // Если ни одно не совпало (default)
        };
    }

    public static IQueryable<Review> ApplySorting(
    this IQueryable<Review> query,
    SortReviewBy? sortBy = SortReviewBy.DateOfCreation,
    bool descending = true)
    {
        return (sortBy ?? SortReviewBy.DateOfCreation) switch
        {
            SortReviewBy.Rating => descending
                ? query.OrderByDescending(r => r.Rating)
                : query.OrderBy(r => r.Rating),

            SortReviewBy.ProductId => descending
                ? query.OrderByDescending(r => r.ProductId)
                : query.OrderBy(r => r.ProductId),

            SortReviewBy.Status => descending
                ? query.OrderByDescending(r => r.Status)
                : query.OrderBy(r => r.Status),

            SortReviewBy.DateOfCreation or _ => descending
                ? query.OrderByDescending(r => r.CreatedAt)
                : query.OrderBy(r => r.CreatedAt)
        };

    }

    public static IQueryable<AgentConversationEntity> ApplyConversationSorting(
    this IQueryable<AgentConversationEntity> query,
    bool descending = true)
    {
        return descending ? query.OrderByDescending(ac => ac.CreatedAt)
            : query.OrderBy(ac => ac.CreatedAt);
    }


    public static IQueryable<T> Pagination<T>(this IQueryable<T> query, int pageNumber, int pageSize)
    {
        return query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize);
    }
}

