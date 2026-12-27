pipeline {
    agent any

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                sh 'dotnet restore Server/Server.csproj'
                sh 'dotnet restore Tests/Tests.csproj'
            }
        }

        stage('Build') {
            steps {
                sh 'dotnet build Server/Server.csproj --configuration Release --no-restore'
                sh 'dotnet build Tests/Tests.csproj --configuration Release --no-restore'
            }
        }

        stage('Start Server') {
            steps {
                sh 'nohup dotnet run --project Server/Server.csproj --configuration Release --no-build > server.log 2>&1 &'
                sh 'sleep 5'
                sh 'cat server.log || true'
            }
        }

        stage('Test') {
            steps {
                sh 'dotnet test Tests/Tests.csproj --configuration Release --no-build'
            }
        }

        stage('Stop Server') {
            steps {
                sh 'pkill -f "Server.dll" || true'
                sh 'pkill -f "dotnet run --project Server" || true'
            }
        }

        stage('Package') {
            steps {
                sh 'docker build -t lab8-medserver:${BUILD_NUMBER} -f Server/Dockerfile .'
                sh 'docker images lab8-medserver'
            }
        }

        stage('Deploy') {
            steps {
                sh 'kubectl set image deployment/riot-server server=lab8-medserver:${BUILD_NUMBER}'
                sh 'kubectl rollout status deployment/riot-server'
                sh 'kubectl get deployments'
                sh 'kubectl get pods'
            }
        }
    }

    post {
        always {
            sh 'pkill -f "Server.dll" || true'
        }
    }
}