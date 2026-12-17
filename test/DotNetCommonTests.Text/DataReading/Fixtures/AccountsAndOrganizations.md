# General

```
RecordType = 0
```

# Accounts

These accounts are used for testing authentication
and account management.

```
@InheritsFrom = General
SecurityClassId = 0
LastLogin = @null
Created = @utcnow
```

| AccountId | Username | FirstName | LastName |
|-----------|----------|-----------|----------|
| 1         | admin    | John      | Smith    |
| 2         | jdoe     | Jane      | Doe      |

# Organizations

```
@InheritsFrom = General
Active = true
```

| OrganizationId | Name        |
|----------------|-------------|
| 1              | Contoso     |
| 2              | Northwind   |