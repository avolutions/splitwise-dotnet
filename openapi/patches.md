# Patches to the upstream spec

`patches.json` is an [RFC 6902 JSON Patch](https://datatracker.ietf.org/doc/html/rfc6902) that
`eng/update-spec.cs` applies to the bundled spec before writing `splitwise.bundled.json`. It fixes errors in the
upstream spec. The generated code is never edited by hand.

Patch paths use the component names after renaming (for example `/components/schemas/User`, not `user`).
Supported operations are `add`, `remove`, `replace` and `test`. If any operation does not apply, for example
because upstream changed, the update fails. Fix or remove the patch, then run the update again.

Operations that address an array element by position (query parameters) are preceded by a `test` of the element's
`name`, so a reordering upstream fails loudly instead of patching the wrong parameter.

## IDs are 64-bit (`format: int64`)

Upstream declares IDs as `type: integer` without a format, which generators map to 32-bit `int`. Splitwise IDs can
exceed 2,147,483,647, and upstream already declares expense IDs as `int64`. Using 64-bit for every ID means no ID
overflows as the numbers grow. Every ID gets `format: int64`:

- the `{id}` path parameter of all 12 endpoints that take one
- the query parameters `group_id` and `friend_id` (`get_expenses`) and `expense_id` (`get_comments`)
- the request body properties of `add_user_to_group`, `remove_user_from_group` and `create_comment`
- every ID property in `components/schemas`: `User.id`, `Debt.from`/`to`, `Group.id`, `Friend.groups[].group_id`,
  `ExpenseCommon.category_id`, `CommentUser.id`, `Share.user_id`, `Comment.id`/`relation_id`,
  `Expense.group_id`/`friendship_id`/`expense_bundle_id`/`repayments[].from`/`to`/`category.id`,
  `EqualGroupSplit.group_id`, `ByShares.group_id`/`users__0__user_id`, `Notification.id`/`created_by`/`source.id`,
  `Category.id`

Counts and sizes stay 32-bit: `limit`, `offset`, `notifications_count`, `comments_count`,
`email_reminder_in_advance` and `Notification.type`.

## `ParentCategory` re-declares `id` and `name` without a type

`ParentCategory` is `allOf: [Category, {...}]`, and the second part lists `id` and `name` again with only an
`example`. Without a type, generators turn them into `object` properties that hide `Category.id` and
`Category.name`. Both are removed, so the typed properties from `Category` apply.

## `create_comment` and `delete_comment` re-declare comment fields without a type

Both responses describe `comment` as `allOf: [Comment, {...}]`, where the second part only repeats `relation_id`,
`comment_type`, `content` and `user` with an `example` (or the same `CommentUser` reference). As with
`ParentCategory`, the untyped properties would become `object` and hide the typed ones, so `content` and
`comment_type` could not be read. `comment` is replaced with a plain reference to `Comment`; the `test` operations
before each replacement fail the update if upstream changes this shape.

## `get_expenses`: `updated_after` has format `update-time`

`update-time` is not a format; every other date parameter uses `date-time`. Replaced with `date-time`.

## `update_user` returns the user wrapped in `user`

The spec documents the updated user as the whole response body. The live API answers like `get_user`:
`{"user": {...}, "errors": []}`. The response schema is replaced with `GetUserResponse`; the `test` operation fails
the update if upstream changes the documented response.
