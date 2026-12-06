-- Professional Network Service Seed Data
-- This script populates the database with sample data for testing

-- Insert sample Persons
INSERT INTO "Persons" ("Id", "Name", "Role", "Company", "AvatarUrl", "LinkedInUrl", "CreatedAt", "UpdatedAt") VALUES
('11111111-1111-1111-1111-111111111111', 'John Smith', 'Senior Software Engineer', 'Tech Corp', 'https://example.com/avatar1.jpg', 'https://linkedin.com/in/johnsmith', NOW(), NOW()),
('22222222-2222-2222-2222-222222222222', 'Jane Doe', 'Product Manager', 'Innovate Inc', 'https://example.com/avatar2.jpg', 'https://linkedin.com/in/janedoe', NOW(), NOW()),
('33333333-3333-3333-3333-333333333333', 'Bob Johnson', 'Tech Lead', 'Dev Solutions', 'https://example.com/avatar3.jpg', 'https://linkedin.com/in/bobjohnson', NOW(), NOW()),
('44444444-4444-4444-4444-444444444444', 'Alice Williams', 'UX Designer', 'Design Studio', 'https://example.com/avatar4.jpg', 'https://linkedin.com/in/alicewilliams', NOW(), NOW()),
('55555555-5555-5555-5555-555555555555', 'Charlie Brown', 'DevOps Engineer', 'Cloud Systems', 'https://example.com/avatar5.jpg', 'https://linkedin.com/in/charliebrown', NOW(), NOW());

-- Insert sample Recommendations
INSERT INTO "Recommendations" ("Id", "PersonId", "Quote", "Category", "IsFeatured", "Status", "SubmittedByUserId", "OptionalUrl", "CreatedAt", "UpdatedAt") VALUES
('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '11111111-1111-1111-1111-111111111111', 'John is an exceptional engineer who consistently delivers high-quality code. His attention to detail and problem-solving skills are outstanding.', 'Work', true, 'approved', NULL, 'https://example.com/project1', NOW(), NOW()),
('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '22222222-2222-2222-2222-222222222222', 'Jane has a remarkable ability to translate complex requirements into clear, actionable plans. Working with her was a pleasure.', 'Work', false, 'approved', NULL, NULL, NOW(), NOW()),
('cccccccc-cccc-cccc-cccc-cccccccccccc', '33333333-3333-3333-3333-333333333333', 'Bob led our team through a challenging migration project with expertise and calm leadership. Highly recommended.', 'Projects', true, 'approved', NULL, 'https://example.com/project2', NOW(), NOW()),
('dddddddd-dddd-dddd-dddd-dddddddddddd', '44444444-4444-4444-4444-444444444444', 'Alice transformed our user experience with her innovative design approach. Her work significantly improved user satisfaction.', 'Projects', false, 'approved', NULL, NULL, NOW(), NOW()),
('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee', '55555555-5555-5555-5555-555555555555', 'Charlie is a mentor who goes above and beyond to help team members grow. His guidance has been invaluable to my career.', 'Mentors', true, 'approved', NULL, NULL, NOW(), NOW());

-- Insert sample Testimonials
INSERT INTO "Testimonials" ("Id", "PersonId", "Rating", "Body", "Status", "CreatedAt", "UpdatedAt") VALUES
('ffffffff-ffff-ffff-ffff-ffffffffffff', '11111111-1111-1111-1111-111111111111', 5, 'Working with John was an absolute pleasure. His technical expertise and collaborative spirit made every project a success.', 'published', NOW(), NOW()),
('11111111-1111-1111-1111-111111111112', '22222222-2222-2222-2222-222222222222', 5, 'Jane is a natural leader who brings out the best in her team. Her strategic thinking and communication skills are exceptional.', 'published', NOW(), NOW()),
('11111111-1111-1111-1111-111111111113', '33333333-3333-3333-3333-333333333333', 4, 'Bob is a dedicated professional who always delivers on his promises. His technical knowledge is impressive.', 'published', NOW(), NOW());

-- Insert sample Endorsements (will need to link to skills after they're created)
INSERT INTO "Endorsements" ("Id", "SkillName", "SkillId", "Score", "EndorsementCount", "CreatedAt", "UpdatedAt") VALUES
('22222222-2222-2222-2222-222222222221', 'C#', NULL, 95, 15, NOW(), NOW()),
('22222222-2222-2222-2222-222222222222', '.NET', NULL, 92, 12, NOW(), NOW()),
('22222222-2222-2222-2222-222222222223', 'Azure', NULL, 88, 8, NOW(), NOW()),
('22222222-2222-2222-2222-222222222224', 'SQL', NULL, 90, 10, NOW(), NOW()),
('22222222-2222-2222-2222-222222222225', 'JavaScript', NULL, 85, 7, NOW(), NOW());

-- Insert sample Mentors
INSERT INTO "Mentors" ("Id", "PersonId", "MentorSince", "FocusArea", "Bio", "Quote", "SortOrder", "Status", "CreatedAt", "UpdatedAt") VALUES
('33333333-3333-3333-3333-333333333331', '55555555-5555-5555-5555-555555555555', '2020-01-01', 'Software Architecture', 'Experienced software architect with 15+ years in enterprise systems. Passionate about mentoring and knowledge sharing.', 'Great mentorship is about empowering others to reach their full potential.', 1, 'published', NOW(), NOW()),
('33333333-3333-3333-3333-333333333332', '11111111-1111-1111-1111-111111111111', '2019-06-01', 'Backend Development', 'Senior backend developer specializing in .NET and cloud technologies. Love helping others grow in their technical careers.', 'The best code is the code that helps others learn and grow.', 2, 'published', NOW(), NOW());

-- Insert sample Peers
INSERT INTO "Peers" ("Id", "PersonId", "ProjectsTogether", "Quote", "SortOrder", "Status", "CreatedAt", "UpdatedAt") VALUES
('44444444-4444-4444-4444-444444444441', '22222222-2222-2222-2222-222222222222', 5, 'We have collaborated on multiple successful projects. Jane brings exceptional project management skills and strategic thinking.', 1, 'published', NOW(), NOW()),
('44444444-4444-4444-4444-444444444442', '33333333-3333-3333-3333-333333333333', 3, 'Bob and I have worked together on several technical initiatives. His leadership and technical expertise are invaluable.', 2, 'published', NOW(), NOW());

-- Insert sample Career Matrix Skills
INSERT INTO "Skills" ("Id", "Name", "Category", "ProficiencyLevel", "YearsOfExperience", "CreatedAt", "UpdatedAt") VALUES
('55555555-5555-5555-5555-555555555551', 'C#', 'Programming', 'Expert', 10, NOW(), NOW()),
('55555555-5555-5555-5555-555555555552', '.NET', 'Framework', 'Expert', 8, NOW(), NOW()),
('55555555-5555-5555-5555-555555555553', 'Azure', 'Cloud', 'Advanced', 6, NOW(), NOW()),
('55555555-5555-5555-5555-555555555554', 'SQL', 'Database', 'Advanced', 7, NOW(), NOW()),
('55555555-5555-5555-5555-555555555555', 'JavaScript', 'Programming', 'Intermediate', 4, NOW(), NOW());

-- Insert sample Skill Groups
INSERT INTO "SkillGroups" ("Id", "Name", "Description", "SortOrder", "CreatedAt", "UpdatedAt") VALUES
('66666666-6666-6666-6666-666666666661', 'Backend Development', 'Server-side development skills', 1, NOW(), NOW()),
('66666666-6666-6666-6666-666666666662', 'Cloud & DevOps', 'Cloud platforms and deployment', 2, NOW(), NOW()),
('66666666-6666-6666-6666-666666666663', 'Databases', 'Database design and management', 3, NOW(), NOW());

-- Insert sample Experiences
INSERT INTO "Experiences" ("Id", "Title", "Company", "Location", "StartDate", "EndDate", "IsCurrent", "Description", "Technologies", "CreatedAt", "UpdatedAt") VALUES
('77777777-7777-7777-7777-777777777771', 'Senior Software Engineer', 'Tech Corp', 'New York, NY', '2020-01-01', NULL, true, 'Leading backend development team for enterprise applications', 'C#, .NET, Azure, SQL', NOW(), NOW()),
('77777777-7777-7777-7777-777777777772', 'Software Engineer', 'Innovate Inc', 'San Francisco, CA', '2017-06-01', '2019-12-31', false, 'Developed web applications and APIs', 'JavaScript, Node.js, React', NOW(), NOW());

-- Insert sample Certifications
INSERT INTO "Certifications" ("Id", "Name", "Issuer", "IssueDate", "ExpiryDate", "CredentialUrl", "CreatedAt", "UpdatedAt") VALUES
('88888888-8888-8888-8888-888888888881', 'Microsoft Certified: Azure Developer Associate', 'Microsoft', '2021-03-15', NULL, 'https://example.com/cert1', NOW(), NOW()),
('88888888-8888-8888-8888-888888888882', 'AWS Certified Solutions Architect', 'Amazon', '2020-08-20', '2023-08-20', 'https://example.com/cert2', NOW(), NOW());

-- Insert sample Learning Goals
INSERT INTO "LearningGoals" ("Id", "Title", "Description", "TargetDate", "Status", "Priority", "CreatedAt", "UpdatedAt") VALUES
('99999999-9999-9999-9999-999999999991', 'Master Kubernetes', 'Deep dive into container orchestration', '2024-06-30', 'In Progress', 'High', NOW(), NOW()),
('99999999-9999-9999-9999-999999999992', 'Learn Rust', 'Explore systems programming with Rust', '2024-12-31', 'Planned', 'Medium', NOW(), NOW());

-- Update endorsements to link to skills
UPDATE "Endorsements" SET "SkillId" = '55555555-5555-5555-5555-555555555551' WHERE "SkillName" = 'C#';
UPDATE "Endorsements" SET "SkillId" = '55555555-5555-5555-5555-555555555552' WHERE "SkillName" = '.NET';
UPDATE "Endorsements" SET "SkillId" = '55555555-5555-5555-5555-555555555553' WHERE "SkillName" = 'Azure';
UPDATE "Endorsements" SET "SkillId" = '55555555-5555-5555-5555-555555555554' WHERE "SkillName" = 'SQL';
UPDATE "Endorsements" SET "SkillId" = '55555555-5555-5555-5555-555555555555' WHERE "SkillName" = 'JavaScript';
