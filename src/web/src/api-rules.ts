// generated from openapi.json by "npm run generate", don't change it yourself
// a constant per schema, so that only the ones that are used are part of the frontend

export const CreatePerson = {
  displayName: { minLength: 1, maxLength: 200, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  givenName: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  familyName: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  locale: { minLength: 1, maxLength: 35, pattern: "^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$(?!\\n)" },
  timeZone: { minLength: 1, maxLength: 64, pattern: "^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$(?!\\n)" },
}

export const CreateRole = {
  name: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
}

export const CreateUser = {
  username: { minLength: 5, maxLength: 100, pattern: "^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$(?!\\n)" },
}

export const RegisterUser = {
  username: { minLength: 5, maxLength: 100, pattern: "^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$(?!\\n)" },
}

export const UpdateEmailAddress = {
  address: { minLength: 1, maxLength: 254, pattern: "^[^@\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]+@[^@\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]+$(?!\\n)" },
}

export const UpdatePerson = {
  displayName: { minLength: 1, maxLength: 200, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  givenName: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  familyName: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
  locale: { minLength: 1, maxLength: 35, pattern: "^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$(?!\\n)" },
  timeZone: { minLength: 1, maxLength: 64, pattern: "^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$(?!\\n)" },
}

export const UpdatePhoneNumber = {
  number: { minLength: 1, maxLength: 16, pattern: "^\\+[1-9][0-9]{1,14}$(?!\\n)" },
}

export const UpdateRole = {
  name: { minLength: 1, maxLength: 100, pattern: "^(?=[\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF]*[^\\s\\u200C\\u200D\\u180B-\\u180D\\u180F\\uFE00-\\uFE0F\\uDB40-\\uDB43\\uDC00-\\uDFFF])[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]([^\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB]*[^\\s\\x00-\\x1F\\x7F-\\x9F\\u00AD\\u034F\\u061C\\u115F\\u1160\\u17B4\\u17B5\\u180E\\u200B\\u200E\\u200F\\u2028-\\u202E\\u2060-\\u206F\\u2800\\u3164\\uFEFF\\uFFA0\\uFFF0-\\uFFFB])?$(?!\\n)" },
}

export const UpdateSystemStatus = {
  message: { maxLength: 500, pattern: "^[^\\u0000-\\u001F\\u007F-\\u009F\\u2028\\u2029]*$(?!\\n)" },
}

export const UpdateUser = {
  username: { minLength: 5, maxLength: 100, pattern: "^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$(?!\\n)" },
}
