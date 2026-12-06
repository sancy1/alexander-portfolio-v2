# Professional Network Service API Documentation

## Overview
The Professional Network Service provides APIs for managing professional recommendations, testimonials, endorsements, mentors, peers, and career matrix data.

## Base URL
`http://localhost:5000/api`

## Authentication
Most endpoints require JWT authentication. Admin endpoints require the "Admin" role.

---

## Recommendations

### Get All Recommendations
**GET** `/recommendations`

Returns paginated recommendations with counts and featured items.

**Query Parameters:**
- `category` (optional): Filter by category (Work, Projects, Mentors, All)
- `sort` (optional): Sort order (date_asc, date_desc) - defaults to date_desc
- `page` (optional): Page number (default: 1)
- `pageSize` (optional): Items per page (default: 20, max: 100)

**Response:**
```json
{
  "items": [
    {
      "id": "guid",
      "person": {
        "id": "guid",
        "name": "string",
        "role": "string",
        "company": "string",
        "avatarUrl": "string",
        "linkedInUrl": "string"
      },
      "quote": "string",
      "category": "string",
      "isFeatured": true,
      "createdAt": "datetime",
      "optionalUrl": "string"
    }
  ],
  "counts": {
    "all": 5,
    "work": 2,
    "projects": 2,
    "mentors": 1
  },
  "featured": [
    // Featured recommendations (max 2)
  ],
  "pagination": {
    "page": 1,
    "pageSize": 20,
    "totalCount": 5,
    "totalPages": 1,
    "hasNextPage": false,
    "hasPreviousPage": false
  }
}
```

### Get Featured Recommendations
**GET** `/recommendations/featured`

Returns up to 2 featured recommendations.

**Response:** Array of RecommendationDto

### Get Recommendation by ID
**GET** `/recommendations/{id}`

Returns a single recommendation.

**Response:** RecommendationDto

### Create Recommendation (Admin Only)
**POST** `/recommendations`

Creates a new recommendation (auto-approved).

**Authorization:** Admin role required

**Request Body:**
```json
{
  "person": {
    "id": "guid",
    "name": "string",
    "role": "string",
    "company": "string",
    "avatarUrl": "string",
    "linkedInUrl": "string"
  },
  "quote": "string",
  "category": "Work|Projects|Mentors",
  "isFeatured": true,
  "optionalUrl": "string"
}
```

**Response:** RecommendationDto

### Submit Recommendation (Authenticated Users)
**POST** `/recommendations/submit`

Submits a recommendation for review (status: pending).

**Authorization:** Any authenticated user

**Request Body:**
```json
{
  "quote": "string",
  "category": "Work|Projects|Mentors",
  "optionalUrl": "string"
}
```

**Response:** UserRecommendationDto (includes status and submittedByUserId)

### Get My Submissions
**GET** `/recommendations/me/submissions`

Returns the current user's submitted recommendations.

**Authorization:** Any authenticated user

**Response:** Array of UserRecommendationDto

### Update Recommendation (Admin Only)
**PUT** `/recommendations/{id}`

Updates an existing recommendation.

**Authorization:** Admin role required

**Request Body:** RecommendationDto

**Response:** RecommendationDto

### Delete Recommendation (Admin Only)
**DELETE** `/recommendations/{id}`

Deletes a recommendation.

**Authorization:** Admin role required

**Response:** 204 No Content

### Approve Recommendation (Admin Only)
**POST** `/recommendations/{id}/approve`

Approves a pending recommendation.

**Authorization:** Admin role required

**Response:** RecommendationDto

### Reject Recommendation (Admin Only)
**POST** `/recommendations/{id}/reject`

Rejects a pending recommendation.

**Authorization:** Admin role required

**Response:** RecommendationDto

---

## Testimonials

### Get All Testimonials
**GET** `/recommendations/testimonials`

Returns all published testimonials.

**Response:** Array of TestimonialDto

### Get Testimonial by ID
**GET** `/recommendations/testimonials/{id}`

Returns a single testimonial.

**Response:** TestimonialDto

### Create Testimonial (Admin Only)
**POST** `/recommendations/testimonials`

Creates a new testimonial (auto-published).

**Authorization:** Admin role required

**Request Body:** TestimonialDto

**Response:** TestimonialDto

### Update Testimonial (Admin Only)
**PUT** `/recommendations/testimonials/{id}`

Updates an existing testimonial.

**Authorization:** Admin role required

**Request Body:** TestimonialDto

**Response:** TestimonialDto

### Delete Testimonial (Admin Only)
**DELETE** `/recommendations/testimonials/{id}`

Deletes a testimonial.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Endorsements

### Get All Endorsements
**GET** `/recommendations/endorsements`

Returns all endorsements.

**Response:** Array of EndorsementDto

### Get Endorsement by ID
**GET** `/recommendations/endorsements/{id}`

Returns a single endorsement.

**Response:** EndorsementDto

### Create Endorsement (Admin Only)
**POST** `/recommendations/endorsements`

Creates a new endorsement.

**Authorization:** Admin role required

**Request Body:** EndorsementDto

**Response:** EndorsementDto

### Update Endorsement (Admin Only)
**PUT** `/recommendations/endorsements/{id}`

Updates an existing endorsement.

**Authorization:** Admin role required

**Request Body:** EndorsementDto

**Response:** EndorsementDto

### Delete Endorsement (Admin Only)
**DELETE** `/recommendations/endorsements/{id}`

Deletes an endorsement.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Mentors

### Get All Mentors
**GET** `/recommendations/mentors`

Returns all published mentors.

**Response:** Array of MentorDto

### Get Mentor by ID
**GET** `/recommendations/mentors/{id}`

Returns a single mentor.

**Response:** MentorDto

### Create Mentor (Admin Only)
**POST** `/recommendations/mentors`

Creates a new mentor (auto-published).

**Authorization:** Admin role required

**Request Body:** MentorDto

**Response:** MentorDto

### Update Mentor (Admin Only)
**PUT** `/recommendations/mentors/{id}`

Updates an existing mentor.

**Authorization:** Admin role required

**Request Body:** MentorDto

**Response:** MentorDto

### Delete Mentor (Admin Only)
**DELETE** `/recommendations/mentors/{id}`

Deletes a mentor.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Peers

### Get All Peers
**GET** `/recommendations/peers`

Returns all published peers.

**Response:** Array of PeerDto

### Get Peer by ID
**GET** `/recommendations/peers/{id}`

Returns a single peer.

**Response:** PeerDto

### Create Peer (Admin Only)
**POST** `/recommendations/peers`

Creates a new peer (auto-published).

**Authorization:** Admin role required

**Request Body:** PeerDto

**Response:** PeerDto

### Update Peer (Admin Only)
**PUT** `/recommendations/peers/{id}`

Updates an existing peer.

**Authorization:** Admin role required

**Request Body:** PeerDto

**Response:** PeerDto

### Delete Peer (Admin Only)
**DELETE** `/recommendations/peers/{id}`

Deletes a peer.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Persons

### Get All Persons
**GET** `/recommendations/persons`

Returns all persons.

**Response:** Array of PersonDto

### Get Person by ID
**GET** `/recommendations/persons/{id}`

Returns a single person.

**Response:** PersonDto

### Create Person (Admin Only)
**POST** `/recommendations/persons`

Creates a new person.

**Authorization:** Admin role required

**Request Body:** PersonDto

**Response:** PersonDto

### Update Person (Admin Only)
**PUT** `/recommendations/persons/{id}`

Updates an existing person.

**Authorization:** Admin role required

**Request Body:** PersonDto

**Response:** PersonDto

### Delete Person (Admin Only)
**DELETE** `/recommendations/persons/{id}`

Deletes a person.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Career Matrix

### Skills

#### Get All Skills
**GET** `/career-matrix/skills`

Returns all skills.

**Response:** Array of SkillDto

#### Get Skill by ID
**GET** `/career-matrix/skills/{id}`

Returns a single skill.

**Response:** SkillDto

#### Create Skill (Admin Only)
**POST** `/career-matrix/skills`

Creates a new skill.

**Authorization:** Admin role required

**Request Body:** SkillDto

**Response:** SkillDto

#### Update Skill (Admin Only)
**PUT** `/career-matrix/skills/{id}`

Updates an existing skill.

**Authorization:** Admin role required

**Request Body:** SkillDto

**Response:** SkillDto

#### Delete Skill (Admin Only)
**DELETE** `/career-matrix/skills/{id}`

Deletes a skill.

**Authorization:** Admin role required

**Response:** 204 No Content

### Skill Groups

#### Get All Skill Groups
**GET** `/career-matrix/skill-groups`

Returns all skill groups.

**Response:** Array of SkillGroupDto

#### Get Skill Group by ID
**GET** `/career-matrix/skill-groups/{id}`

Returns a single skill group.

**Response:** SkillGroupDto

#### Create Skill Group (Admin Only)
**POST** `/career-matrix/skill-groups`

Creates a new skill group.

**Authorization:** Admin role required

**Request Body:** SkillGroupDto

**Response:** SkillGroupDto

#### Update Skill Group (Admin Only)
**PUT** `/career-matrix/skill-groups/{id}`

Updates an existing skill group.

**Authorization:** Admin role required

**Request Body:** SkillGroupDto

**Response:** SkillGroupDto

#### Delete Skill Group (Admin Only)
**DELETE** `/career-matrix/skill-groups/{id}`

Deletes a skill group.

**Authorization:** Admin role required

**Response:** 204 No Content

### Experiences

#### Get All Experiences
**GET** `/career-matrix/experiences`

Returns all experiences.

**Response:** Array of ExperienceDto

#### Get Experience by ID
**GET** `/career-matrix/experiences/{id}`

Returns a single experience.

**Response:** ExperienceDto

#### Create Experience (Admin Only)
**POST** `/career-matrix/experiences`

Creates a new experience.

**Authorization:** Admin role required

**Request Body:** ExperienceDto

**Response:** ExperienceDto

#### Update Experience (Admin Only)
**PUT** `/career-matrix/experiences/{id}`

Updates an existing experience.

**Authorization:** Admin role required

**Request Body:** ExperienceDto

**Response:** ExperienceDto

#### Delete Experience (Admin Only)
**DELETE** `/career-matrix/experiences/{id}`

Deletes an experience.

**Authorization:** Admin role required

**Response:** 204 No Content

### Certifications

#### Get All Certifications
**GET** `/career-matrix/certifications`

Returns all certifications.

**Response:** Array of CertificationDto

#### Get Certification by ID
**GET** `/career-matrix/certifications/{id}`

Returns a single certification.

**Response:** CertificationDto

#### Create Certification (Admin Only)
**POST** `/career-matrix/certifications`

Creates a new certification.

**Authorization:** Admin role required

**Request Body:** CertificationDto

**Response:** CertificationDto

#### Update Certification (Admin Only)
**PUT** `/career-matrix/certifications/{id}`

Updates an existing certification.

**Authorization:** Admin role required

**Request Body:** CertificationDto

**Response:** CertificationDto

#### Delete Certification (Admin Only)
**DELETE** `/career-matrix/certifications/{id}`

Deletes a certification.

**Authorization:** Admin role required

**Response:** 204 No Content

### Learning Goals

#### Get All Learning Goals
**GET** `/career-matrix/learning-goals`

Returns all learning goals.

**Response:** Array of LearningGoalDto

#### Get Learning Goal by ID
**GET** `/career-matrix/learning-goals/{id}`

Returns a single learning goal.

**Response:** LearningGoalDto

#### Create Learning Goal (Admin Only)
**POST** `/career-matrix/learning-goals`

Creates a new learning goal.

**Authorization:** Admin role required

**Request Body:** LearningGoalDto

**Response:** LearningGoalDto

#### Update Learning Goal (Admin Only)
**PUT** `/career-matrix/learning-goals/{id}`

Updates an existing learning goal.

**Authorization:** Admin role required

**Request Body:** LearningGoalDto

**Response:** LearningGoalDto

#### Delete Learning Goal (Admin Only)
**DELETE** `/career-matrix/learning-goals/{id}`

Deletes a learning goal.

**Authorization:** Admin role required

**Response:** 204 No Content

---

## Outbox Pattern (Internal)

### Get Pending Events
**GET** `/outbox/pending`

Returns pending outbox events for notification-service polling.

**Response:** Array of OutboxEventDto

### Acknowledge Events
**POST** `/outbox/ack`

Marks events as processed.

**Request Body:** Array of event IDs

**Response:** 204 No Content

---

## Error Responses

All endpoints return standard HTTP status codes:
- `200 OK` - Successful GET/PUT/POST
- `201 Created` - Successful POST with resource creation
- `204 No Content` - Successful DELETE
- `400 Bad Request` - Invalid request data
- `401 Unauthorized` - Missing or invalid authentication
- `403 Forbidden` - Insufficient permissions
- `404 Not Found` - Resource not found
- `500 Internal Server Error` - Server error

Error responses include a message field:
```json
{
  "message": "Error description"
}
```

---

## Database Schema

The service uses PostgreSQL with the following main tables:
- `Persons` - Shared person identity
- `Recommendations` - Professional recommendations
- `Testimonials` - Client testimonials
- `Endorsements` - Skill endorsements
- `Mentors` - Mentor profiles
- `Peers` - Peer profiles
- `Skills` - Career matrix skills
- `SkillGroups` - Skill categories
- `Experiences` - Work experience
- `Certifications` - Professional certifications
- `LearningGoals` - Learning objectives
- `OutboxEvents` - Event outbox for reliable messaging

---

## Event Publishing

The service publishes events to the outbox pattern for the following actions:
- `recommendation.created`
- `recommendation.updated`
- `recommendation.deleted`
- `recommendation.approved`
- `recommendation.rejected`
- `recommendation.submitted`
- `testimonial.created`
- `testimonial.updated`
- `testimonial.deleted`
- `endorsement.created`
- `endorsement.updated`
- `endorsement.deleted`
- `mentor.created`
- `mentor.updated`
- `mentor.deleted`
- `peer.created`
- `peer.updated`
- `peer.deleted`
- `skill.created`
- `skill.updated`
- `skill.deleted`
- `skillgroup.created`
- `skillgroup.updated`
- `skillgroup.deleted`
- `experience.created`
- `experience.updated`
- `experience.deleted`
- `certification.created`
- `certification.updated`
- `certification.deleted`
- `learninggoal.created`
- `learninggoal.updated`
- `learninggoal.deleted`

Events are consumed by the notification-service for real-time notifications.
