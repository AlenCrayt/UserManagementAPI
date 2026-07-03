# Testing the Fixed API Endpoints

## How to Run
1. Start the API: `dotnet run`
2. The API will run at `https://localhost:5001` (HTTPS) or `http://localhost:5000` (HTTP)
3. Use the `.http` file or curl commands below to test

---

## Issue 1: Input Validation Tests

### Test 1.1: Missing Name Validation
**Endpoint:** POST /users
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "",
  "email": "test@example.com",
  "role": "User"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "name": ["Name is required"]
}
```

---

### Test 1.2: Invalid Email Format
**Endpoint:** POST /users
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "John Doe",
  "email": "invalid-email",
  "role": "User"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "email": ["Invalid email format"]
}
```

---

### Test 1.3: Name Too Short
**Endpoint:** POST /users
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "J",
  "email": "john@example.com",
  "role": "User"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "name": ["Name must be between 2 and 100 characters"]
}
```

---

### Test 1.4: Role Too Long
**Endpoint:** POST /users
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "John Doe",
  "email": "john@example.com",
  "role": "ThisRoleNameIsWayTooLongAndExceedsTheMaximumLimitOf50Characters"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "role": ["Role must be between 2 and 50 characters"]
}
```

---

### Test 1.5: Duplicate Email Detection
**Endpoint:** POST /users (second request)
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "Alice Smith",
  "email": "alice@example.com",
  "role": "User"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "message": "Email already exists"
}
```

---

### Test 1.6: Valid User Creation (Sanitized Input)
**Endpoint:** POST /users
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "  Jane Doe  ",
  "email": "  JANE@EXAMPLE.COM  ",
  "role": "  Admin  "
}
```
**Expected Response:** 201 Created
```json
{
  "id": 3,
  "name": "Jane Doe",
  "email": "jane@example.com",
  "role": "Admin"
}
```
**Note:** Input is trimmed and email is lowercased

---

## Issue 2: Error Handling Tests

### Test 2.1: Global Exception Handling
**Endpoint:** GET /users (with simulated error)
**Expected Response:** 500 Internal Server Error
```json
{
  "message": "An unexpected error occurred.",
  "details": "Exception details here"
}
```

---

### Test 2.2: Invalid User ID (Negative)
**Endpoint:** GET /users/-5
```http
GET https://localhost:5001/users/-5
```
**Expected Response:** 400 Bad Request
```json
{
  "message": "User ID must be greater than 0"
}
```

---

### Test 2.3: Invalid User ID (Zero)
**Endpoint:** GET /users/0
```http
GET https://localhost:5001/users/0
```
**Expected Response:** 400 Bad Request
```json
{
  "message": "User ID must be greater than 0"
}
```

---

### Test 2.4: User Not Found
**Endpoint:** GET /users/9999
```http
GET https://localhost:5001/users/9999
```
**Expected Response:** 404 Not Found
```json
{
  "message": "User with ID 9999 not found"
}
```

---

### Test 2.5: DELETE Non-Existent User
**Endpoint:** DELETE /users/9999
```http
DELETE https://localhost:5001/users/9999
```
**Expected Response:** 404 Not Found
```json
{
  "message": "User with ID 9999 not found"
}
```

---

### Test 2.6: UPDATE with Invalid ID
**Endpoint:** PUT /users/-1
```http
PUT https://localhost:5001/users/-1
Content-Type: application/json

{
  "name": "Updated Name",
  "email": "updated@example.com",
  "role": "Admin"
}
```
**Expected Response:** 400 Bad Request
```json
{
  "message": "User ID must be greater than 0"
}
```

---

## Issue 3: Performance Optimization Tests

### Test 3.1: Fast User Lookup (O(1) Cache)
**Endpoint:** GET /users/1

**Before Fix:** O(n) linear search through list
**After Fix:** O(1) dictionary lookup via cache

```http
GET https://localhost:5001/users/1
```
**Expected Response:** 200 OK
```json
{
  "id": 1,
  "name": "Alice Johnson",
  "email": "alice@example.com",
  "role": "Admin"
}
```

**Performance Expectation:**
- With 100 users: <1ms response time
- With 10,000 users: <1ms response time
- With 1,000,000 users: <1ms response time

---

### Test 3.2: List All Users (Should Still Be Fast)
**Endpoint:** GET /users
```http
GET https://localhost:5001/users
```
**Expected Response:** 200 OK (array of all users)

---

### Test 3.3: Cache Invalidation on Delete
1. Create new user → ID 3 added to cache
2. Delete user 3 → ID 3 removed from cache
3. Try to get user 3 → 404 Not Found (removed from cache)

```http
DELETE https://localhost:5001/users/3
```
Then:
```http
GET https://localhost:5001/users/3
```
**Expected Response:** 404 Not Found

---

## Regression Tests (Existing Functionality)

### Test R1: Valid User Creation
```http
POST https://localhost:5001/users
Content-Type: application/json

{
  "name": "Test User",
  "email": "test@example.com",
  "role": "User"
}
```
**Expected:** 201 Created with new user data

---

### Test R2: Valid User Update
```http
PUT https://localhost:5001/users/1
Content-Type: application/json

{
  "name": "Updated Alice",
  "email": "alice.updated@example.com",
  "role": "SuperAdmin"
}
```
**Expected:** 200 OK with updated user data

---

### Test R3: Valid User Delete
```http
DELETE https://localhost:5001/users/2
```
**Expected:** 204 No Content

---

## Performance Load Test (Optional)

Use Apache Bench or similar tool:
```bash
ab -n 10000 -c 100 https://localhost:5001/users/1
```

Expected result: Consistently fast response times (<1ms) regardless of load

---

## Using the .http File

The project includes `UserManagementAPI.http` file for testing in VS Code:

1. Install REST Client extension
2. Open UserManagementAPI.http
3. Click "Send Request" above each request
4. View responses in output panel

---

## Summary Checklist

- [ ] All validation tests pass (validation working)
- [ ] All error handling tests pass (error handling working)
- [ ] Performance tests show consistent fast response times (optimization working)
- [ ] No regressions in existing functionality
- [ ] Cache is synchronized correctly (add/update/delete)

